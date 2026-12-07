using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrderService.Data;
using OrderService.DTOs;
using OrderService.Models;
using OrderService.Services;
using Razorpay.Api;
using MassTransit;
using Shop.Contracts;

namespace OrderService.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class OrderController : ControllerBase
    {
        private readonly OrderDbContext _db;
        private readonly IConfiguration _config;
        private readonly MainApiClient _main;
        private readonly CouponClient _coupons;
        private readonly IPublishEndpoint _publish;

        public OrderController(OrderDbContext db, IConfiguration config, MainApiClient main,
            CouponClient coupons, IPublishEndpoint publish)
        {
            _db = db;
            _config = config;
            _main = main;
            _coupons = coupons;
            _publish = publish;
        }

        private int GetCurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        // POST /api/order/coupon-preview  { code, cartItemIds }  -> preview only, nothing is consumed
        [HttpPost("coupon-preview")]
        public async Task<IActionResult> CouponPreview([FromBody] CouponPreviewRequestDto dto)
        {
            var snap = await _main.GetSnapshotAsync(dto.CartItemIds, 0);
            if (snap == null)
                return StatusCode(503, new { message = "Shop service is unavailable. Please try again." });
            if (snap.Items.Count == 0)
                return BadRequest(new { message = "No items selected for checkout." });

            var subTotal = snap.Items.Sum(i => i.Price * i.Quantity);

            if (string.IsNullOrWhiteSpace(dto.Code))
                return Ok(new { valid = false, message = "Enter a coupon code.", subTotal, discount = 0m, total = subTotal });

            var r = await _coupons.ValidateAsync(dto.Code.Trim(), subTotal);
            if (r == null)
                return Ok(new { valid = false, message = "Coupon service is unavailable. Remove the coupon to continue without it.",
                                subTotal, discount = 0m, total = subTotal });

            return Ok(r);
        }

        // POST /api/order/create
        [HttpPost("create")]
        public async Task<IActionResult> CreateOrder([FromBody] CreateOrderRequestDto? dto)
        {
            var userId = GetCurrentUserId();

            if (dto?.AddressId == null)
                return BadRequest(new { message = "Please select a delivery address." });

            var snap = await _main.GetSnapshotAsync(dto.CartItemIds, dto.AddressId.Value);
            if (snap == null)
                return StatusCode(503, new { message = "Shop service is unavailable. Please try again." });
            if (snap.Items.Count == 0)
                return BadRequest(new { message = "No items selected for checkout." });
            if (snap.Address == null)
                return BadRequest(new { message = "Selected address was not found." });

            foreach (var i in snap.Items)
                if (i.Stock < i.Quantity)
                    return BadRequest(new { message = $"Only {i.Stock} of {i.Name} left in stock." });

            var subTotal = snap.Items.Sum(i => i.Price * i.Quantity);
            decimal discount = 0m, total = subTotal;
            string? appliedCode = null;
            int? appliedCouponId = null;

            var code = dto.CouponCode?.Trim();
            if (!string.IsNullOrWhiteSpace(code))
            {
                var r = await _coupons.ValidateAsync(code, subTotal);
                if (r == null)
                    return StatusCode(502, new { message = "Coupon service is unavailable. Remove the coupon to continue without it." });
                if (!r.Valid)
                    return BadRequest(new { message = r.Message });

                discount = r.Discount;
                total = r.Total;
                appliedCode = r.Code;
                appliedCouponId = r.CouponId;
            }

            if (total < 1m)
                return BadRequest(new { message = "The order total must be at least \u20B91." });

            var amountInPaise = (int)Math.Round(total * 100m);
            var keyId = _config["Razorpay:KeyId"]!;
            var keySecret = _config["Razorpay:KeySecret"]!;

            string razorpayOrderId;
            try
            {
                var client = new RazorpayClient(keyId, keySecret);
                var options = new Dictionary<string, object>
                {
                    { "amount", amountInPaise },
                    { "currency", "INR" },
                    { "receipt", $"receipt_{userId}_{DateTime.UtcNow.Ticks}" }
                };
                Razorpay.Api.Order rzp = client.Order.Create(options);
                razorpayOrderId = rzp["id"].ToString();
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Razorpay error: " + ex.Message });
            }

            var a = snap.Address;
            var order = new Models.Order
            {
                UserId = userId,
                Status = "Pending",
                SubTotal = subTotal,
                DiscountAmount = discount,
                TotalAmount = total,
                CouponCode = appliedCode,
                CouponId = appliedCouponId,
                CartItemIdsCsv = string.Join(",", snap.Items.Select(i => i.CartItemId)),
                ShippingName = a.FullName,
                ShippingPhone = a.Phone,
                ShippingLine1 = a.Line1,
                ShippingLine2 = a.Line2,
                ShippingCity = a.City,
                ShippingState = a.State,
                ShippingPincode = a.Pincode,
                RazorpayOrderId = razorpayOrderId
            };
            foreach (var i in snap.Items)
                order.Items.Add(new OrderItem
                {
                    ProductId = i.ProductId, ProductName = i.Name, Price = i.Price, Quantity = i.Quantity
                });

            _db.Orders.Add(order);
            await _db.SaveChangesAsync();

            return Ok(new CreateOrderResponseDto
            {
                RazorpayOrderId = razorpayOrderId,
                KeyId = keyId,
                AmountInPaise = amountInPaise,
                SubTotal = subTotal,
                Discount = discount,
                Total = total
            });
        }

        // POST /api/order/verify
        [HttpPost("verify")]
        public async Task<IActionResult> VerifyPayment(VerifyPaymentDto dto)
        {
            var userId = GetCurrentUserId();

            var order = await _db.Orders.Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.RazorpayOrderId == dto.RazorpayOrderId && o.UserId == userId);
            if (order == null)
                return NotFound(new { message = "Order not found." });

            if (order.Status == "Paid")
                return Ok(new { message = "Order already confirmed.", orderId = order.Id });

            _ = new RazorpayClient(_config["Razorpay:KeyId"]!, _config["Razorpay:KeySecret"]!);
            var attributes = new Dictionary<string, string>
            {
                { "razorpay_order_id", dto.RazorpayOrderId },
                { "razorpay_payment_id", dto.RazorpayPaymentId },
                { "razorpay_signature", dto.RazorpaySignature }
            };
            try { Utils.verifyPaymentSignature(attributes); }
            catch (Exception) { return BadRequest(new { message = "Payment verification failed." }); }

            // 1. The money is taken, so confirm the order FIRST and remember the follow-up work.
            order.Status = "Paid";
            order.RazorpayPaymentId = dto.RazorpayPaymentId;
            order.FulfilmentPending = true;
            order.CouponRedeemPending = order.CouponId.HasValue;
            await _db.SaveChangesAsync();

            // 2. Announce the paid order. The main API (stock, cart) and CouponService (redeem) react to it.
            //    The flags mean "event not published yet"; the retry job republishes if this fails.
            try
            {
                await _publish.Publish(new OrderPaid(
                    order.Id,
                    order.UserId,
                    order.Items.Select(i => new OrderPaidItem(i.ProductId, i.Quantity)).ToList(),
                    order.CouponId,
                    order.DiscountAmount));

                order.FulfilmentPending = false;
                order.CouponRedeemPending = false;
                await _db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine("PUBLISH OrderPaid FAILED (will retry): " + ex.Message);
            }

            return Ok(new { message = "Payment verified, order placed.", orderId = order.Id });
        }

        // GET /api/order/my-orders  (paid orders only)
        [HttpGet("my-orders")]
        public async Task<IActionResult> GetMyOrders()
        {
            var userId = GetCurrentUserId();

            var orders = await _db.Orders
                .Where(o => o.UserId == userId && o.Status == "Paid")
                .OrderByDescending(o => o.CreatedAt)
                .Select(o => new OrderResponseDto
                {
                    Id = o.Id,
                    SubTotal = o.SubTotal > 0 ? o.SubTotal : o.TotalAmount,
                    DiscountAmount = o.DiscountAmount,
                    CouponCode = o.CouponCode,
                    TotalAmount = o.TotalAmount,
                    Status = o.Status,
                    CreatedAt = o.CreatedAt,
                    ShippingName = o.ShippingName,
                    ShippingPhone = o.ShippingPhone,
                    ShippingLine1 = o.ShippingLine1,
                    ShippingLine2 = o.ShippingLine2,
                    ShippingCity = o.ShippingCity,
                    ShippingState = o.ShippingState,
                    ShippingPincode = o.ShippingPincode,
                    Items = o.Items.Select(i => new OrderItemResponseDto
                    {
                        ProductId = i.ProductId,
                        ProductName = i.ProductName,
                        Price = i.Price,
                        Quantity = i.Quantity
                    }).ToList()
                })
                .ToListAsync();

            return Ok(orders);
        }
    }
}
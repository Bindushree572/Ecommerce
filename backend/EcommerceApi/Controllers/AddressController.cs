using System.Security.Claims;
using EcommerceApi.Data;
using EcommerceApi.DTOs;
using EcommerceApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EcommerceApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "User")]
    public class AddressController : ControllerBase
    {
        private readonly AppDbContext _db;
        public AddressController(AppDbContext db) => _db = db;

        private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        private static AddressResponseDto ToDto(Address a) => new()
        {
            Id = a.Id, FullName = a.FullName, Phone = a.Phone, Line1 = a.Line1, Line2 = a.Line2,
            City = a.City, State = a.State, Pincode = a.Pincode, IsDefault = a.IsDefault
        };

        // GET /api/address   (default address first)
        [HttpGet]
        public async Task<IActionResult> GetMine()
        {
            var userId = CurrentUserId;
            var list = await _db.Addresses
                .Where(a => a.UserId == userId)
                .OrderByDescending(a => a.IsDefault).ThenByDescending(a => a.CreatedAt)
                .ToListAsync();
            return Ok(list.Select(ToDto));
        }

        // POST /api/address
        [HttpPost]
        public async Task<IActionResult> Create(SaveAddressDto dto)
        {
            var userId = CurrentUserId;

            var hasAny = await _db.Addresses.AnyAsync(a => a.UserId == userId);
            var makeDefault = dto.IsDefault || !hasAny;          // the first address is always the default

            if (makeDefault)
                await _db.Addresses.Where(a => a.UserId == userId && a.IsDefault)
                    .ExecuteUpdateAsync(s => s.SetProperty(a => a.IsDefault, false));

            var address = new Address
            {
                UserId = userId,
                FullName = dto.FullName.Trim(),
                Phone = dto.Phone.Trim(),
                Line1 = dto.Line1.Trim(),
                Line2 = string.IsNullOrWhiteSpace(dto.Line2) ? null : dto.Line2.Trim(),
                City = dto.City.Trim(),
                State = dto.State.Trim(),
                Pincode = dto.Pincode.Trim(),
                IsDefault = makeDefault
            };
            _db.Addresses.Add(address);
            await _db.SaveChangesAsync();
            return Ok(ToDto(address));
        }

        // PUT /api/address/5
        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, SaveAddressDto dto)
        {
            var userId = CurrentUserId;
            var address = await _db.Addresses.FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId);
            if (address == null) return NotFound(new { message = "Address not found." });

            if (dto.IsDefault && !address.IsDefault)
                await _db.Addresses.Where(a => a.UserId == userId && a.IsDefault)
                    .ExecuteUpdateAsync(s => s.SetProperty(a => a.IsDefault, false));

            address.FullName = dto.FullName.Trim();
            address.Phone = dto.Phone.Trim();
            address.Line1 = dto.Line1.Trim();
            address.Line2 = string.IsNullOrWhiteSpace(dto.Line2) ? null : dto.Line2.Trim();
            address.City = dto.City.Trim();
            address.State = dto.State.Trim();
            address.Pincode = dto.Pincode.Trim();
            if (dto.IsDefault) address.IsDefault = true;

            await _db.SaveChangesAsync();
            return Ok(ToDto(address));
        }

        // DELETE /api/address/5   (hard delete; old orders keep their own copy of the address)
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            var userId = CurrentUserId;
            var address = await _db.Addresses.FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId);
            if (address == null) return NotFound(new { message = "Address not found." });

            var wasDefault = address.IsDefault;
            _db.Addresses.Remove(address);
            await _db.SaveChangesAsync();

            if (wasDefault)                                       // give the default to the newest remaining one
            {
                var next = await _db.Addresses.Where(a => a.UserId == userId)
                    .OrderByDescending(a => a.CreatedAt).FirstOrDefaultAsync();
                if (next != null) { next.IsDefault = true; await _db.SaveChangesAsync(); }
            }
            return Ok(new { message = "Address deleted." });
        }
    }
}
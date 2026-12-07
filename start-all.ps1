$root = $PSScriptRoot

function Start-Part($title, $folder, $command) {
    $full = Join-Path $root $folder
    Start-Process powershell -ArgumentList @(
        "-NoExit", "-Command",
        "`$Host.UI.RawUI.WindowTitle = '$title'; cd '$full'; $command"
    )
}

Start-Part "Shop backend (5000)"    "backend\EcommerceApi" "dotnet run"
Start-Part "Coupon service (5300)"  "CouponService"        "dotnet run"
Start-Part "Order service (5400)"   "OrderService"         "dotnet run"
Start-Part "Review service (5200)"  "ReviewService"        "dotnet run"
Start-Sleep -Seconds 6
Start-Part "API Gateway (5100)"     "ApiGateway"           "dotnet run"
Start-Part "Frontend (5173)"        "frontend"             "npm run dev"

Write-Host "All parts started. Open http://localhost:5173"
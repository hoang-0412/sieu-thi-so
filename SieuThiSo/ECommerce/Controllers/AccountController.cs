using ECommerce.Models.Enums;
using ECommerce.Services;
using ECommerce.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers;

public class AccountController : Controller
{
    private readonly AuthService _authService;
    private readonly CartService _cartService;

    public AccountController(AuthService authService, CartService cartService)
    {
        _authService = authService;
        _cartService = cartService;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var res = await _authService.LoginAsync(model.Identifier, model.Password);
        if (!res.Success || res.Data is null)
        {
            ModelState.AddModelError(string.Empty, res.Message);
            return View(model);
        }

        await this.SignInWithCookieAsync(res.Data, model.RememberMe);
        await _cartService.MergeGuestCartToUserAsync(res.Data.Id);

        TempData["Success"] = $"Xin chào, {res.Data.FullName}!";

        if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            return Redirect(model.ReturnUrl);

        if (res.Data.Roles.Any(r => r.Name is RoleNames.Admin or RoleNames.Sales or RoleNames.Warehouse))
            return RedirectToAction("Index", "AdminDashboard");

        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        return View(new RegisterViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var res = await _authService.RegisterAsync(model);
        if (!res.Success)
        {
            ModelState.AddModelError(string.Empty, res.Message);
            return View(model);
        }

        var (user, token) = res.Data;
        await this.SignInWithCookieAsync(user);
        await _cartService.MergeGuestCartToUserAsync(user.Id);

        var confirmUrl = Url.Action(nameof(ConfirmEmail), "Account", new { token }, Request.Scheme);
        TempData["Success"] = "Đăng ký thành công! Vui lòng xác thực email.";
        TempData["SimulatedEmailLink"] = confirmUrl;
        TempData["SimulatedEmailLabel"] = "Xác thực Email tài khoản ngay";
        return RedirectToAction(nameof(Profile));
    }

    [HttpGet]
    public async Task<IActionResult> ConfirmEmail(string token)
    {
        var res = await _authService.ConfirmEmailAsync(token);
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return User.Identity?.IsAuthenticated == true
            ? RedirectToAction(nameof(Profile))
            : RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var res = await _authService.CreatePasswordResetTokenAsync(model.Email);
        if (res.Success && !string.IsNullOrEmpty(res.Data))
        {
            var resetUrl = Url.Action(nameof(ResetPassword), "Account", new { token = res.Data }, Request.Scheme);
            TempData["SimulatedEmailLink"] = resetUrl;
            TempData["SimulatedEmailLabel"] = "Mở liên kết đặt lại mật khẩu";
        }
        TempData["Info"] = "Nếu email tồn tại trong hệ thống, liên kết đặt lại mật khẩu đã được gửi.";
        return View(model);
    }

    [HttpGet]
    public IActionResult ResetPassword(string token) => View(new ResetPasswordViewModel { Token = token });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var res = await _authService.ResetPasswordAsync(model.Token, model.NewPassword);
        if (!res.Success)
        {
            ModelState.AddModelError(string.Empty, res.Message);
            return View(model);
        }
        TempData["Success"] = res.Message;
        return RedirectToAction(nameof(Login));
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var profile = await _authService.GetProfileAsync(this.GetUserId()!.Value);
        if (profile is null) return RedirectToAction(nameof(Login));
        return View(profile);
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProfile(UpdateProfileViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Vui lòng nhập đầy đủ họ tên và số điện thoại hợp lệ.";
            return RedirectToAction(nameof(Profile));
        }

        this.SetFlash(await _authService.UpdateProfileAsync(this.GetUserId()!.Value, model));
        return RedirectToAction(nameof(Profile));
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResendConfirmEmail()
    {
        var res = await _authService.CreateEmailConfirmationTokenForUserAsync(this.GetUserId()!.Value);
        if (!res.Success || string.IsNullOrEmpty(res.Data))
        {
            TempData["Error"] = res.Message;
            return RedirectToAction(nameof(Profile));
        }

        var confirmUrl = Url.Action(nameof(ConfirmEmail), "Account", new { token = res.Data }, Request.Scheme);
        TempData["Info"] = "Liên kết xác thực email đã sẵn sàng.";
        TempData["SimulatedEmailLink"] = confirmUrl;
        TempData["SimulatedEmailLabel"] = "Xác thực Email tài khoản ngay";
        return RedirectToAction(nameof(Profile));
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Dữ liệu đổi mật khẩu không hợp lệ.";
            return RedirectToAction(nameof(Profile));
        }
        this.SetFlash(await _authService.ChangePasswordAsync(this.GetUserId()!.Value, model.CurrentPassword, model.NewPassword));
        return RedirectToAction(nameof(Profile));
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveAddress(AddressFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Vui lòng nhập đầy đủ thông tin địa chỉ.";
            return RedirectToAction(nameof(Profile));
        }
        this.SetFlash(await _authService.SaveAddressAsync(this.GetUserId()!.Value, model));
        return RedirectToAction(nameof(Profile));
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetDefaultAddress(Guid addressId)
    {
        this.SetFlash(await _authService.SetDefaultAddressAsync(this.GetUserId()!.Value, addressId));
        return RedirectToAction(nameof(Profile));
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAddress(Guid addressId)
    {
        this.SetFlash(await _authService.DeleteAddressAsync(this.GetUserId()!.Value, addressId));
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult AccessDenied() => View();
}

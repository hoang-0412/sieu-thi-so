using ECommerce.Security;
using ECommerce.Services;
using ECommerce.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Controllers.Api;

[ApiController]
[Route("api/auth")]
public class AuthApiController : ControllerBase
{
    private readonly AuthService _authService;
    private readonly JwtService _jwtService;

    public AuthApiController(AuthService authService, JwtService jwtService)
    {
        _authService = authService;
        _jwtService = jwtService;
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] ApiLoginRequest request)
    {
        var res = await _authService.LoginAsync(request.Identifier, request.Password);
        if (!res.Success || res.Data is null)
            return Unauthorized(new { message = res.Message });

        var roles = res.Data.Roles.Select(r => r.Name).ToList();
        var token = _jwtService.GenerateToken(res.Data, roles);
        return Ok(new
        {
            token,
            user = new
            {
                res.Data.Id,
                res.Data.Email,
                res.Data.FullName,
                res.Data.PhoneNumber,
                roles
            }
        });
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] ApiRegisterRequest request)
    {
        var res = await _authService.RegisterAsync(new RegisterViewModel
        {
            FullName = request.FullName,
            Email = request.Email,
            PhoneNumber = request.PhoneNumber,
            Password = request.Password,
            ConfirmPassword = request.Password
        });

        if (!res.Success)
            return BadRequest(new { message = res.Message });

        var (user, confirmToken) = res.Data;
        var roles = user.Roles.Select(r => r.Name).ToList();
        var token = _jwtService.GenerateToken(user, roles);
        return Ok(new
        {
            token,
            confirmToken,
            user = new { user.Id, user.Email, user.FullName, roles }
        });
    }

    [HttpGet("confirm-email")]
    public async Task<IActionResult> ConfirmEmail([FromQuery] string token)
        => this.ToApiResponse(await _authService.ConfirmEmailAsync(token));

    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword([FromBody] ApiForgotPasswordRequest request)
    {
        var res = await _authService.CreatePasswordResetTokenAsync(request.Email);
        return Ok(new { message = res.Message, resetToken = res.Success ? res.Data : null });
    }

    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] ApiResetPasswordRequest request)
        => this.ToApiResponse(await _authService.ResetPasswordAsync(request.Token, request.NewPassword));

    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName)]
    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var userId = this.GetUserId();
        if (!userId.HasValue) return Unauthorized();

        var profile = await _authService.GetProfileAsync(userId.Value);
        if (profile is null) return NotFound();

        return Ok(new
        {
            profile.UserId,
            profile.Email,
            profile.FullName,
            profile.PhoneNumber,
            profile.IsEmailConfirmed,
            profile.Roles,
            profile.Addresses
        });
    }

    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName)]
    [HttpPut("profile")]
    public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileViewModel model)
        => this.ToApiResponse(await _authService.UpdateProfileAsync(this.GetUserId()!.Value, model));

    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName)]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ApiChangePasswordRequest request)
        => this.ToApiResponse(await _authService.ChangePasswordAsync(this.GetUserId()!.Value, request.CurrentPassword, request.NewPassword));

    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName)]
    [HttpGet("addresses")]
    public async Task<IActionResult> GetAddresses()
        => Ok(await _authService.GetAddressesAsync(this.GetUserId()!.Value));

    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName)]
    [HttpPost("addresses")]
    public async Task<IActionResult> AddAddress([FromBody] AddressFormViewModel model)
    {
        model.Id = null;
        return this.ToApiResponse(await _authService.SaveAddressAsync(this.GetUserId()!.Value, model));
    }

    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName)]
    [HttpPut("addresses/{id:guid}")]
    public async Task<IActionResult> UpdateAddress(Guid id, [FromBody] AddressFormViewModel model)
    {
        model.Id = id;
        return this.ToApiResponse(await _authService.SaveAddressAsync(this.GetUserId()!.Value, model));
    }

    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName)]
    [HttpPut("addresses/{id:guid}/default")]
    public async Task<IActionResult> SetDefaultAddress(Guid id)
        => this.ToApiResponse(await _authService.SetDefaultAddressAsync(this.GetUserId()!.Value, id));

    [Authorize(AuthenticationSchemes = JwtBearerAuthHandler.SchemeName)]
    [HttpDelete("addresses/{id:guid}")]
    public async Task<IActionResult> DeleteAddress(Guid id)
        => this.ToApiResponse(await _authService.DeleteAddressAsync(this.GetUserId()!.Value, id));
}

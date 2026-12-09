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

        var (user, _) = res.Data;
        var roles = user.Roles.Select(r => r.Name).ToList();
        var token = _jwtService.GenerateToken(user, roles);
        return Ok(new
        {
            token,
            user = new { user.Id, user.Email, user.FullName, roles }
        });
    }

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
            profile.Roles
        });
    }
}

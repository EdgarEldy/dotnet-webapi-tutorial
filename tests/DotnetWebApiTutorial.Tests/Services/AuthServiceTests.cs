using System.IdentityModel.Tokens.Jwt;
using DotnetWebApiTutorial.Dtos.Auth;
using DotnetWebApiTutorial.Exceptions;
using DotnetWebApiTutorial.Models.Identity;
using DotnetWebApiTutorial.Services.Implementations;
using DotnetWebApiTutorial.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Moq;

namespace DotnetWebApiTutorial.Tests.Services;

public class AuthServiceTests
{
    private readonly Mock<UserManager<AppUser>> _userManagerMock = CreateMockUserManager();
    private readonly Mock<IEmailSender> _emailSenderMock = new();
    private readonly AuthService _sut;

    public AuthServiceTests()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "unit-test-signing-key-at-least-32-bytes-long!",
                ["Jwt:Issuer"] = "TestIssuer",
                ["Jwt:Audience"] = "TestAudience",
                ["Jwt:ExpiryMinutes"] = "60",
                ["AppUrl:Frontend"] = "http://localhost:4200"
            })
            .Build();

        _sut = new AuthService(_userManagerMock.Object, _emailSenderMock.Object, configuration);
    }

    // The well-known trick for mocking UserManager<TUser>: its public API is
    // (almost) entirely virtual specifically so it can be Moq'd like this,
    // without providing a real IUserStore-backed implementation. The store
    // mock passed to the constructor is never actually exercised because
    // every UserManager method AuthService calls is Setup individually below
    // — the constructor just needs a non-null IUserStore<AppUser> to satisfy
    // its own null-check.
    private static Mock<UserManager<AppUser>> CreateMockUserManager()
    {
        var store = new Mock<IUserStore<AppUser>>();
        return new Mock<UserManager<AppUser>>(store.Object, null!, null!, null!, null!, null!, null!, null!, null!);
    }

    [Fact]
    public async Task RegisterAsync_CreatesUserDisabled_AndSendsConfirmationEmailWithLink()
    {
        var request = new RegisterRequest("Ada", "Lovelace", "ada@example.com", "P@ssw0rd123!");
        AppUser? createdUser = null;

        _userManagerMock.Setup(m => m.FindByEmailAsync(request.Email)).ReturnsAsync((AppUser?)null);
        _userManagerMock
            .Setup(m => m.CreateAsync(It.IsAny<AppUser>(), request.Password))
            .Callback<AppUser, string>((user, _) =>
            {
                user.Id = "user-1";
                createdUser = user;
            })
            .ReturnsAsync(IdentityResult.Success);
        _userManagerMock.Setup(m => m.AddToRoleAsync(It.IsAny<AppUser>(), "User")).ReturnsAsync(IdentityResult.Success);
        _userManagerMock.Setup(m => m.GenerateEmailConfirmationTokenAsync(It.IsAny<AppUser>())).ReturnsAsync("confirm-token");

        await _sut.RegisterAsync(request);

        Assert.NotNull(createdUser);
        Assert.Equal("ada@example.com", createdUser!.Email);
        // EmailConfirmed is never set by RegisterAsync, so it stays at the
        // IdentityUser default (false) — the account is created disabled.
        Assert.False(createdUser.EmailConfirmed);

        _userManagerMock.Verify(m => m.AddToRoleAsync(createdUser, "User"), Times.Once);
        _emailSenderMock.Verify(
            e => e.SendAsync(
                "ada@example.com",
                It.IsAny<string>(),
                It.Is<string>(body =>
                    body.Contains("http://localhost:4200/confirm-email") &&
                    body.Contains("email=ada%40example.com") &&
                    body.Contains("token=confirm-token"))),
            Times.Once);
    }

    [Fact]
    public async Task RegisterAsync_ThrowsBusinessRuleException_WhenEmailAlreadyRegistered()
    {
        var request = new RegisterRequest("Ada", "Lovelace", "taken@example.com", "P@ssw0rd123!");
        _userManagerMock.Setup(m => m.FindByEmailAsync(request.Email)).ReturnsAsync(new AppUser { Email = request.Email });

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.RegisterAsync(request));

        _userManagerMock.Verify(m => m.CreateAsync(It.IsAny<AppUser>(), It.IsAny<string>()), Times.Never);
        _emailSenderMock.Verify(e => e.SendAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task LoginAsync_ThrowsBusinessRuleException_AndNeverChecksPassword_WhenEmailNotConfirmed()
    {
        var user = new AppUser { Id = "u1", Email = "unconfirmed@example.com", EmailConfirmed = false };
        _userManagerMock.Setup(m => m.FindByEmailAsync(user.Email!)).ReturnsAsync(user);

        var request = new LoginRequest(user.Email!, "any-password");

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.LoginAsync(request));

        Assert.Contains("confirm", exception.Message, StringComparison.OrdinalIgnoreCase);
        // Ordering matters: the password must never even be checked once an
        // unconfirmed account is detected.
        _userManagerMock.Verify(m => m.CheckPasswordAsync(It.IsAny<AppUser>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task LoginAsync_ThrowsBusinessRuleException_WhenPasswordIsIncorrect_ForConfirmedAccount()
    {
        var user = new AppUser { Id = "u2", Email = "confirmed@example.com", EmailConfirmed = true };
        _userManagerMock.Setup(m => m.FindByEmailAsync(user.Email!)).ReturnsAsync(user);
        _userManagerMock.Setup(m => m.CheckPasswordAsync(user, "wrong-password")).ReturnsAsync(false);

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.LoginAsync(new LoginRequest(user.Email!, "wrong-password")));

        _userManagerMock.Verify(m => m.CheckPasswordAsync(user, "wrong-password"), Times.Once);
    }

    [Fact]
    public async Task LoginAsync_ReturnsSignedJwtWithExpectedClaims_WhenConfirmedAndPasswordValid()
    {
        var user = new AppUser { Id = "u3", Email = "confirmed@example.com", EmailConfirmed = true };
        _userManagerMock.Setup(m => m.FindByEmailAsync(user.Email!)).ReturnsAsync(user);
        _userManagerMock.Setup(m => m.CheckPasswordAsync(user, "correct-password")).ReturnsAsync(true);
        _userManagerMock.Setup(m => m.GetRolesAsync(user)).ReturnsAsync(new List<string> { "User" });

        var result = await _sut.LoginAsync(new LoginRequest(user.Email!, "correct-password"));

        Assert.False(string.IsNullOrWhiteSpace(result.Token));
        Assert.Equal(user.Email, result.Email);
        Assert.Contains("User", result.Roles);
        Assert.True(result.ExpiresAt > DateTime.UtcNow);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(result.Token);
        Assert.Equal(user.Id, jwt.Claims.Single(c => c.Type == JwtRegisteredClaimNames.Sub).Value);
        Assert.Equal(user.Email, jwt.Claims.Single(c => c.Type == JwtRegisteredClaimNames.Email).Value);
        Assert.Contains(jwt.Claims, c => c.Type == JwtRegisteredClaimNames.Jti);
        Assert.Contains(jwt.Claims, c => c.Type == System.Security.Claims.ClaimTypes.Role && c.Value == "User");
    }

    [Fact]
    public async Task ForgotPasswordAsync_SendsResetEmail_WhenAccountExists()
    {
        var user = new AppUser { Id = "u4", Email = "exists@example.com" };
        _userManagerMock.Setup(m => m.FindByEmailAsync("exists@example.com")).ReturnsAsync(user);
        _userManagerMock.Setup(m => m.GeneratePasswordResetTokenAsync(user)).ReturnsAsync("reset-token");

        await _sut.ForgotPasswordAsync(new ForgotPasswordRequest("exists@example.com"));

        _emailSenderMock.Verify(
            e => e.SendAsync("exists@example.com", It.IsAny<string>(), It.Is<string>(b => b.Contains("token=reset-token"))),
            Times.Once);
    }

    [Fact]
    public async Task ForgotPasswordAsync_DoesNotThrow_AndSendsNoEmail_WhenAccountDoesNotExist()
    {
        _userManagerMock.Setup(m => m.FindByEmailAsync("missing@example.com")).ReturnsAsync((AppUser?)null);

        // No exception for a non-existent account — same generic outcome as
        // the "account exists" branch, from the caller's point of view.
        var exception = await Record.ExceptionAsync(() => _sut.ForgotPasswordAsync(new ForgotPasswordRequest("missing@example.com")));

        Assert.Null(exception);
        _emailSenderMock.Verify(e => e.SendAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task ResetPasswordAsync_CallsUserManagerResetPassword_WithSuppliedToken()
    {
        var user = new AppUser { Id = "u5", Email = "reset@example.com" };
        _userManagerMock.Setup(m => m.FindByEmailAsync(user.Email!)).ReturnsAsync(user);
        _userManagerMock
            .Setup(m => m.ResetPasswordAsync(user, "the-token", "N3wP@ssword!"))
            .ReturnsAsync(IdentityResult.Success);

        await _sut.ResetPasswordAsync(new ResetPasswordRequest(user.Email!, "the-token", "N3wP@ssword!"));

        _userManagerMock.Verify(m => m.ResetPasswordAsync(user, "the-token", "N3wP@ssword!"), Times.Once);
    }

    [Fact]
    public async Task ResetPasswordAsync_ThrowsBusinessRuleException_WhenTokenIsInvalid()
    {
        var user = new AppUser { Id = "u6", Email = "reset-fail@example.com" };
        _userManagerMock.Setup(m => m.FindByEmailAsync(user.Email!)).ReturnsAsync(user);
        _userManagerMock
            .Setup(m => m.ResetPasswordAsync(user, "stale-token", "N3wP@ssword!"))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Invalid token." }));

        await Assert.ThrowsAsync<BusinessRuleException>(
            () => _sut.ResetPasswordAsync(new ResetPasswordRequest(user.Email!, "stale-token", "N3wP@ssword!")));
    }

    [Fact]
    public async Task ConfirmEmailAsync_CallsUserManagerConfirmEmail_WithSuppliedToken()
    {
        var user = new AppUser { Id = "u7", Email = "confirm@example.com" };
        _userManagerMock.Setup(m => m.FindByEmailAsync(user.Email!)).ReturnsAsync(user);
        _userManagerMock.Setup(m => m.ConfirmEmailAsync(user, "the-token")).ReturnsAsync(IdentityResult.Success);

        await _sut.ConfirmEmailAsync(new ConfirmEmailRequest(user.Email!, "the-token"));

        _userManagerMock.Verify(m => m.ConfirmEmailAsync(user, "the-token"), Times.Once);
    }

    [Fact]
    public async Task ResendConfirmationAsync_SendsNewToken_WhenAccountExistsAndUnconfirmed()
    {
        var user = new AppUser { Id = "u8", Email = "unconfirmed2@example.com", EmailConfirmed = false };
        _userManagerMock.Setup(m => m.FindByEmailAsync(user.Email!)).ReturnsAsync(user);
        _userManagerMock.Setup(m => m.GenerateEmailConfirmationTokenAsync(user)).ReturnsAsync("fresh-token");

        await _sut.ResendConfirmationAsync(new ResendConfirmationRequest(user.Email!));

        _emailSenderMock.Verify(
            e => e.SendAsync(user.Email!, It.IsAny<string>(), It.Is<string>(b => b.Contains("token=fresh-token"))),
            Times.Once);
    }

    [Theory]
    [InlineData(true)] // account exists but is already confirmed
    [InlineData(false)] // account does not exist at all
    public async Task ResendConfirmationAsync_IsANoOp_WhenAccountAlreadyConfirmedOrMissing(bool accountExistsAndConfirmed)
    {
        const string email = "no-op@example.com";
        _userManagerMock
            .Setup(m => m.FindByEmailAsync(email))
            .ReturnsAsync(accountExistsAndConfirmed ? new AppUser { Email = email, EmailConfirmed = true } : null);

        await _sut.ResendConfirmationAsync(new ResendConfirmationRequest(email));

        _userManagerMock.Verify(m => m.GenerateEmailConfirmationTokenAsync(It.IsAny<AppUser>()), Times.Never);
        _emailSenderMock.Verify(e => e.SendAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }
}

using FluentValidation;
using Nstech.Shared.Application;
using Nstech.Shared.Core.Results;

namespace Nstech.Modules.Identity.Application;

internal sealed record UserIdentity(Guid Id, string Username, string Role, Guid? CustomerId, Guid SecurityStamp);
public sealed record TokenResponse(string AccessToken, string TokenType, int ExpiresIn);
public sealed record LoginRequest(string? Username, string? Password);

internal interface IUserCredentialStore
{
    Task<UserIdentity?> AuthenticateAsync(string username, string password, CancellationToken cancellationToken);
}

internal interface ITokenGenerator
{
    TokenResponse Generate(UserIdentity identity);
}

internal sealed class IssueTokenValidator : AbstractValidator<LoginRequest>
{
    public IssueTokenValidator()
    {
        RuleFor(command => command.Username).NotEmpty().MaximumLength(128)
            .WithMessage("Informe um usuário com até 128 caracteres.").OverridePropertyName("username");
        RuleFor(command => command.Password).NotEmpty().MaximumLength(1024)
            .WithMessage("Informe uma senha com até 1024 caracteres.").OverridePropertyName("password");
    }
}

internal sealed class IssueTokenHandler(
    IUserCredentialStore credentials, ITokenGenerator tokens, IValidator<LoginRequest> validator)
{
    private static readonly Error InvalidCredentials = new(
        "auth.invalid_credentials", "Usuário ou senha inválidos.", ErrorType.Unauthorized);

    public async Task<Result<TokenResponse>> HandleAsync(LoginRequest command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (!validation.IsValid)
            return Result<TokenResponse>.Failure(ValidationError.From(validation));

        var user = await credentials.AuthenticateAsync(command.Username!, command.Password!, cancellationToken);
        return user is null ? Result<TokenResponse>.Failure(InvalidCredentials)
            : Result<TokenResponse>.Success(tokens.Generate(user));
    }
}

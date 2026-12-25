using System.Security.Claims;
using TestingDataFactory.Api.Controllers.Response;
using TestingDataFactory.Api.Errors;
using TestingDataFactory.Users;

namespace TestingDataFactory.Api.Controllers.Extensions;

public static class UserExtensions
{
    public static UserResponse ToResponse(this User user) =>
        new(new UserDto(user.FirstName, user.LastName, user.Email));

    public static Guid GetRequiredUserId(this ClaimsPrincipal user)
    {
        if (Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) && userId != Guid.Empty)
            return userId;

        throw new ApiException(StatusCodes.Status401Unauthorized, ErrorCode.Unauthorized, "Требуется вход в систему");
    }
}

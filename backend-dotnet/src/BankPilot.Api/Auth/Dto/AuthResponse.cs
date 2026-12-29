using BankPilot.Auth.Entity;

namespace BankPilot.Auth.Dto;

public record AuthResponse(Guid UserId, UserType UserType, string Username, string ApiKey, Guid? ProfileId)
{
    public override string ToString() =>
        $"AuthResponse[userId={UserId}, userType={UserType}, username={Username}]";
}

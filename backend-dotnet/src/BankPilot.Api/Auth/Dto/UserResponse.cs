using BankPilot.Auth.Entity;

namespace BankPilot.Auth.Dto;

public record UserResponse(Guid UserId, UserType UserType, string Username, string Name, string Email,
    string Phone, string? EmployeeId, Guid? ProfileId);

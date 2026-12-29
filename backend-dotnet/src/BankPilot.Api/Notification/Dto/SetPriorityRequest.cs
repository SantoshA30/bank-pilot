using System.ComponentModel.DataAnnotations;
using BankPilot.Loan.Entity;

namespace BankPilot.Notification.Dto;

public record SetPriorityRequest(
    [Required(ErrorMessage = "priority is mandatory")] ApplicationPriority? Priority,
    [StringLength(255, ErrorMessage = "reason must be at most 255 characters")] string? Reason,
    DateOnly? Deadline);

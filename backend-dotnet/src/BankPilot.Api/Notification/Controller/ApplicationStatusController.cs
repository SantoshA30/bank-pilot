using BankPilot.Notification.Dto;
using BankPilot.Notification.Service;
using Microsoft.AspNetCore.Mvc;

namespace BankPilot.Notification.Controller;

[ApiController]
[Route("/loan-applications")]
public class ApplicationStatusController(IApplicationStatusService statusService,
    IApplicationPriorityService priorityService) : ControllerBase
{
    [HttpGet("{applicationId}/status")]
    public ApplicationStatusResponse GetApplicationStatus(Guid applicationId) =>
        statusService.GetStatus(applicationId);

    [HttpPut("{applicationId}/priority")]
    public PriorityResultResponse SetApplicationPriority(Guid applicationId, [FromBody] SetPriorityRequest request) =>
        priorityService.SetPriority(applicationId, request);
}

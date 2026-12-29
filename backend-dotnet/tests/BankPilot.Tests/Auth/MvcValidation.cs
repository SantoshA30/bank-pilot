using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace BankPilot.Tests.Auth;

/// <summary>Validates DTOs with the same MVC validator the controllers use (record parameter attributes).</summary>
public static class MvcValidation
{
    private static readonly ApiFactory Factory = new();

    public static HashSet<string> Violations(object dto)
    {
        using var scope = Factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var validator = sp.GetRequiredService<IObjectModelValidator>();
        var metadata = sp.GetRequiredService<IModelMetadataProvider>();
        var context = new ActionContext(new Microsoft.AspNetCore.Http.DefaultHttpContext { RequestServices = sp },
            new RouteData(), new ActionDescriptor());
        validator.Validate(context, new ValidationStateDictionary(), string.Empty, dto);
        return context.ModelState.Values
            .SelectMany(v => v.Errors)
            .Select(e => e.ErrorMessage)
            .ToHashSet();
    }
}

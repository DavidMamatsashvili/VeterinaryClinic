using Microsoft.AspNetCore.Mvc;
using VeterinaryClinic.Api.Application.Common;

namespace VeterinaryClinic.Api.Presentation;

public static class FailureResponses
{
    /// <summary>The HTTP answer to a change that a service refused.</summary>
    public static ActionResult Refused(this ControllerBase controller, Failure failure)
    {
        if (failure.Kind == FailureKind.Invalid)
        {
            controller.ModelState.AddModelError(failure.Field!, failure.Message);
            return controller.ValidationProblem(controller.ModelState);
        }

        return controller.Problem(
            title: failure.Message,
            statusCode: failure.Kind switch
            {
                FailureKind.NotFound => StatusCodes.Status404NotFound,
                FailureKind.Forbidden => StatusCodes.Status403Forbidden,
                _ => StatusCodes.Status409Conflict,
            });
    }

    public static ActionResult<T> Respond<T>(this ControllerBase controller, Result<T> result) =>
        result.Failure is { } failure ? controller.Refused(failure) : result.Value!;
}

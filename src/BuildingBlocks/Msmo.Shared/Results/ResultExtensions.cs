using Microsoft.AspNetCore.Http;

namespace Msmo.Shared.Results;

public static class ResultExtensions
{
    public static IResult ToHttpResult(this Result result)
    {
        if (result.IsSuccess)
            return Microsoft.AspNetCore.Http.Results.NoContent();

        return ToProblem(result.Error);
    }

    public static IResult ToHttpResult<T>(this Result<T> result, Func<T, IResult>? onSuccess = null)
    {
        if (result.IsSuccess)
            return onSuccess is not null
                ? onSuccess(result.Value)
                : Microsoft.AspNetCore.Http.Results.Ok(result.Value);

        return ToProblem(result.Error);
    }

    public static IResult ToProblem(this Error error)
    {
        var statusCode = (int)error.Type;
        var title = error.Type switch
        {
            ErrorType.Validation => "Validation Error",
            ErrorType.Unauthorized => "Unauthorized",
            ErrorType.Forbidden => "Forbidden",
            ErrorType.NotFound => "Not Found",
            ErrorType.Conflict => "Conflict",
            ErrorType.TooManyRequests => "Too Many Requests",
            _ => "Server Error"
        };

        return Microsoft.AspNetCore.Http.Results.Problem(
            statusCode: statusCode,
            title: title,
            detail: error.Message,
            extensions: new Dictionary<string, object?>
            {
                ["code"] = error.Code
            });
    }
}

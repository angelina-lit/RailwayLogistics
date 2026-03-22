namespace Server.Application.Common;

public sealed record ApplicationError(ApplicationErrorType Type, string Code, string Message)
{
    public static ApplicationError Validation(string message, string code = "validation") =>
        new(ApplicationErrorType.Validation, code, message);

    public static ApplicationError Unexpected(string message, string code = "unexpected") =>
        new(ApplicationErrorType.Unexpected, code, message);
}

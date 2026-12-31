using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

using Uia.DriverServer.Middlewares;
using Uia.DriverServer.Models;

namespace Uia.DriverServer.Domain.UnitTests;

[TestClass]
[TestCategory("ErrorHandlingMiddleware")]
[TestCategory("UnitTest")]
public sealed class ErrorHandlingMiddlewareTests
{
    // Writes responses with the property names the driver uses.
    private static readonly JsonSerializerOptions s_jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    [TestMethod(DisplayName = "Verify that a failed request answers 500 with the error message.")]
    public async Task InvokeExceptionTestAsync()
    {
        // Act: run a request that throws.
        var (statusCode, body) = await InvokeAsync(
            session: "known",
            next: _ => throw new InvalidOperationException("The window is gone.")
        );

        // Assert: the client receives the reason, not an empty body.
        Assert.AreEqual(expected: 500, actual: statusCode);
        Assert.Contains(substring: "The window is gone.", value: body);
    }

    [TestMethod(DisplayName = "Verify that a rejected input answers 400 with the W3C error code.")]
    public async Task InvokeInvalidInputTestAsync()
    {
        // Act: run a request the driver rejects.
        var (statusCode, body) = await InvokeAsync(
            session: "known",
            next: _ => throw new InvalidInputException(
                message: "The key 'x1' is not supported.",
                innerException: new JsonException("internal detail")
            )
        );

        // Assert: the response names the W3C error and the key.
        Assert.AreEqual(expected: 400, actual: statusCode);
        Assert.Contains(substring: "invalid argument", value: body);
        Assert.Contains(substring: "x1", value: body);
        Assert.DoesNotContain(substring: "internal detail", value: body);
    }

    [TestMethod(DisplayName = "Verify that a request on an unknown session answers 404, also when it throws.")]
    public async Task InvokeUnknownSessionTestAsync()
    {
        // Act: run one request that succeeds and one that fails because the session does not exist.
        var (completedStatus, completedBody) = await InvokeAsync(
            session: "unknown",
            next: _ => Task.CompletedTask
        );
        var (failedStatus, failedBody) = await InvokeAsync(
            session: "unknown",
            next: _ => throw new InvalidOperationException()
        );

        // Assert: both responses name the session as the problem.
        Assert.AreEqual(expected: 404, actual: completedStatus);
        Assert.Contains(substring: "invalid session id", value: completedBody);
        Assert.AreEqual(expected: 404, actual: failedStatus);
        Assert.Contains(substring: "invalid session id", value: failedBody);
    }

    [TestMethod(DisplayName = "Verify that a request without a required field keeps its 400 status and its details.")]
    public async Task InvokeValidationTestAsync()
    {
        // Arrange: the answer of the model validation for a request without its field.
        const string details = """
            {
                "errors": {
                    "ScanCodes": [
                        "The ScanCodes field is required."
                    ]
                }
            }
            """;

        // Act: run a request that model validation rejects.
        var (statusCode, body) = await InvokeAsync(session: "known", next: SendDetails);

        // Assert: the client sees a rejection that names the field.
        Assert.AreEqual(expected: 400, actual: statusCode);
        Assert.Contains(substring: "The ScanCodes field is required.", value: body);

        return;

        // Answers as the framework does when a required field is missing.
        static Task SendDetails(HttpContext context)
        {
            context.Response.StatusCode = 400;

            return context.Response.WriteAsync(details, context.RequestAborted);
        }
    }

    // Runs one request through the middleware of a server that has a single session named "known".
    private static async Task<(int StatusCode, string Body)> InvokeAsync(
        string session,
        RequestDelegate next
    )
    {
        // Arrange the domain with the only repository the middleware reads.
        var sessions = new Dictionary<string, UiaSessionResponseModel>
        {
            ["known"] = new UiaSessionResponseModel()
        };
        var repository = new SessionsRepository(sessions, NullLogger<SessionsRepository>.Instance);
        var domain = new UiaDomain(
            actionsRepository: null,
            documentRepository: null,
            elementsRepository: null,
#if RELEASE_EMGU || DEBUG_EMGU
            ocrRepository: null,
#endif
            sessionRepository: repository
        );

        // Capture the response body in memory, so the test can read what the client receives.
        using var stream = new MemoryStream();
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.RouteValues["session"] = session;
        context.Response.Body = stream;

        // Run the request and read what the client receives.
        var logger = NullLogger<ErrorHandlingMiddleware>.Instance;
        await new ErrorHandlingMiddleware(domain, logger, s_jsonOptions, next).InvokeAsync(context);

        return (context.Response.StatusCode, Encoding.UTF8.GetString(stream.ToArray()));
    }
}

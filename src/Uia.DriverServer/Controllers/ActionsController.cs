/*
 * CHANGE LOG - keep only last 5 threads
 * 
 * RESSOURCES
 */
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Swashbuckle.AspNetCore.Annotations;

using Uia.DriverServer.Domain;
using Uia.DriverServer.Models;

namespace Uia.DriverServer.Controllers
{
    [Route("wd/hub"), Route("/")]
    [ApiController]
    [SwaggerTag(
        description: Catalog.Tag,
        externalDocsUrl: "https://www.w3.org/TR/webdriver/#actions")]
    public class ActionsController(IUiaDomain domain) : ControllerBase
    {
        // Initialize the UIA domain interface
        private readonly IUiaDomain _domain = domain;

        // DELETE session/{session}/actions
        [HttpDelete]
        [Route("session/{session}/actions")]
        [SwaggerOperation(
            Summary = Catalog.ResetActions.Summary,
            Description = Catalog.ResetActions.Description
        )]
        [SwaggerResponse(StatusCodes.Status200OK, Catalog.ResetActions.Responses.Ok)]
        [SwaggerResponse(StatusCodes.Status404NotFound, Catalog.ResetActions.Responses.NotFound)]
        [SwaggerResponse(
            StatusCodes.Status500InternalServerError,
            Catalog.ResetActions.Responses.InternalServerError
        )]
        public IActionResult ResetActions([SwaggerParameter(Description = Catalog.ResetActions.Parameters.Session)] string session)
        {
            // Get the session model using the domain's session repository
            var sessionModel = _domain.SessionsRepository.GetSession(session).Session;

            // The middleware skips the session check for DELETE requests, so answer an unknown session here
            if (sessionModel == null)
            {
                return NotFound(WebDriverResponseModel.NewInvalidSessionResponse(session));
            }

            // Release the keys and buttons the session still holds
            _domain.ActionsRepository.ResetActions(sessionModel);

            // Return an OK response indicating nothing is held
            return new JsonResult(new WebDriverResponseModel())
            {
                StatusCode = StatusCodes.Status200OK
            };
        }

        // POST session/{session}/actions
        [HttpPost]
        [Route("session/{session}/actions")]
        [SwaggerOperation(
            Summary = Catalog.SendActions.Summary,
            Description = Catalog.SendActions.Description
        )]
        [SwaggerResponse(StatusCodes.Status200OK, Catalog.SendActions.Responses.Ok)]
        [SwaggerResponse(StatusCodes.Status400BadRequest, Catalog.SendActions.Responses.BadRequest)]
        [SwaggerResponse(StatusCodes.Status404NotFound, Catalog.SendActions.Responses.NotFound)]
        [SwaggerResponse(
            StatusCodes.Status500InternalServerError,
            Catalog.SendActions.Responses.InternalServerError
        )]
        public IActionResult SendActions(
            [SwaggerParameter(Description = Catalog.SendActions.Parameters.Session)] string session,
            [SwaggerRequestBody(Description = Catalog.SendActions.Parameters.Data)] ActionsModel data
        )
        {
            // Get the session model using the domain's session repository
            var sessionModel = _domain.SessionsRepository.GetSession(session).Session;

            // Stop at an unknown session first, because a pointer move needs no session and would still run
            if (sessionModel == null)
            {
                return NotFound(WebDriverResponseModel.NewInvalidSessionResponse(session));
            }

            // Send the User32 actions to the session
            _domain.ActionsRepository.SendActions(sessionModel, data);

            // Return an OK response indicating the actions were sent successfully
            return new JsonResult(new WebDriverResponseModel())
            {
                StatusCode = StatusCodes.Status200OK
            };
        }

        #region *** Nested Types ***
        // Holds the published wording of this controller. Clients receive it through the OpenAPI document.
        private static class Catalog
        {
            public const string Tag = "Controller for UI Automation User32-related actions";

            // Wording that several actions share, so one edit changes all of them.
            private static class Common
            {
                public const string Session = "The unique identifier for the session.";
                public const string SessionNotFound = "Session not found. The session ID provided does not exist.";
            }

            // Wording of the ResetActions action.
            public static class ResetActions
            {
                public const string Summary = "Releases the keys and mouse buttons the session still holds.";
                public const string Description = "Releases every key and mouse button that earlier actions of the " +
                    "session pressed and did not release, the last pressed first.";

                // Parameter wording, one constant for each parameter.
                public static class Parameters
                {
                    public const string Session = Common.Session;
                }

                // Response wording, one constant for each status.
                public static class Responses
                {
                    public const string Ok = "The keys and buttons are released.";
                    public const string NotFound = Common.SessionNotFound;
                    public const string InternalServerError = "Windows did not accept every release, so a key or a " +
                        "button can still be down.";
                }
            }

            // Wording of the SendActions action.
            public static class SendActions
            {
                public const string Summary = "Sends User32 actions to the specified session.";
                public const string Description = "Performs User32-based actions in the session identified by the " +
                    "given session ID. These actions interact directly with native Windows User32 APIs.";

                // Parameter wording, one constant for each parameter.
                public static class Parameters
                {
                    public const string Session = Common.Session;
                    public const string Data = "The data containing the User32 actions to be performed.";
                }

                // Response wording, one constant for each status.
                public static class Responses
                {
                    public const string Ok = "Actions sent successfully.";
                    public const string BadRequest = "Invalid request. A required value is missing, or an action " +
                        "type, key, button, coordinate, origin or duration is not supported. No action was performed.";
                    public const string NotFound = Common.SessionNotFound;
                    public const string InternalServerError = "Internal server error. An action failed, for example " +
                        "because Windows did not accept the input.";
                }
            }
        }
        #endregion
    }
}

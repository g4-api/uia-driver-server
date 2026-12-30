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
        description: "Controller for UI Automation User32-related actions",
        externalDocsUrl: "https://www.w3.org/TR/webdriver/#actions")]
    public class ActionsController(IUiaDomain domain) : ControllerBase
    {
        // Initialize the UIA domain interface
        private readonly IUiaDomain _domain = domain;

        // DELETE session/{session}/actions
        [HttpDelete]
        [Route("session/{session}/actions")]
        [SwaggerOperation(
            Summary = "Releases the keys and mouse buttons the session still holds.",
            Description = "Releases every key and mouse button that earlier actions of the session pressed and did not release, the last pressed first."
        )]
        [SwaggerResponse(200, "The keys and buttons are released.")]
        [SwaggerResponse(404, "Session not found. The session ID provided does not exist.")]
        [SwaggerResponse(
            500,
            "Windows did not accept every release, so a key or a button can still be down."
        )]
        public IActionResult ReleaseActions([SwaggerParameter(Description = "The unique identifier for the session.")] string session)
        {
            // Get the session model using the domain's session repository
            var sessionModel = _domain.SessionsRepository.GetSession(session).Session;

            // The middleware skips the session check for DELETE requests, so answer an unknown session here
            if (sessionModel == null)
            {
                return NotFound(WebDriverResponseModel.NewInvalidSessionResponse(session));
            }

            // Release the keys and buttons the session still holds
            _domain.ActionsRepository.ReleaseActions(sessionModel);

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
            Summary = "Sends User32 actions to the specified session.",
            Description = "Performs User32-based actions in the session identified by the given session ID. These actions interact directly with native Windows User32 APIs."
        )]
        [SwaggerResponse(200, "Actions sent successfully.")]
        [SwaggerResponse(
            400,
            "Invalid request. An action type or a key is not supported. No action was performed."
        )]
        [SwaggerResponse(404, "Session not found. The session ID provided does not exist.")]
        [SwaggerResponse(
            500,
            "Internal server error. An action failed, for example because Windows did not accept the input."
        )]
        public IActionResult SendActions(
            [SwaggerParameter(Description = "The unique identifier for the session.")] string session,
            [SwaggerRequestBody(Description = "The data containing the User32 actions to be performed.")] ActionsModel data)
        {
            // Get the session model using the domain's session repository
            var sessionModel = _domain.SessionsRepository.GetSession(session).Session;

            // Send the User32 actions to the session
            _domain.ActionsRepository.SendActions(sessionModel, data);

            // Return an OK response indicating the actions were sent successfully
            return new JsonResult(new WebDriverResponseModel())
            {
                StatusCode = StatusCodes.Status200OK
            };
        }
    }
}

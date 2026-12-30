/*
 * CHANGE LOG - keep only last 5 threads
 * 
 * RESSOURCES
 */
using Uia.DriverServer.Models;

namespace Uia.DriverServer.Domain
{
    /// <summary>
    /// Defines the methods for handling and sending actions to the system.
    /// </summary>
    public interface IActionsRepository
    {
        /// <summary>
        /// Releases every key and mouse button that earlier actions of the session still hold.
        /// </summary>
        /// <param name="session">The session model containing session details.</param>
        /// <exception cref="NativeInputException">Windows refused a release, so a key or a button can still be down.</exception>
        void ReleaseActions(UiaSessionResponseModel session);

        /// <summary>
        /// Sends a series of actions to the system based on the provided session and actions model.
        /// </summary>
        /// <param name="session">The session model containing session details.</param>
        /// <param name="actionsModel">The actions model containing the actions to be sent.</param>
        /// <exception cref="InvalidInputException">An action type or a key is not supported; no action is performed.</exception>
        /// <exception cref="NativeInputException">Windows did not accept every input; the keys already pressed stay held.</exception>
        /// <remarks>
        /// The input sources run together, one tick at a time, as the W3C WebDriver specification defines. A key that
        /// the actions press and do not release stays held until a later request releases it.
        /// </remarks>
        void SendActions(UiaSessionResponseModel session, ActionsModel actionsModel);
    }
}

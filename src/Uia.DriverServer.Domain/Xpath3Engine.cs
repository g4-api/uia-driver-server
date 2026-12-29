using G4.Xpath.Core;
using G4.Xpath.Uia;

using Microsoft.AspNetCore.Http;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

using Uia.DriverServer.Extensions;
using Uia.DriverServer.Models;

using UIAutomationClient;

namespace Uia.DriverServer.Domain;

/// <summary>
/// Resolves locators with the G4.Xpath.Uia engine and returns the results in the driver's element model.
/// </summary>
/// <remarks>
/// The class only computes results. The repository that calls it owns the session element cache.
/// The <c>.</c> and <c>..</c> steps that open a locator are resolved here with the raw tree walker, because the
/// driver lets a parent step leave the window and G4.Xpath.Uia stops at the window that encloses the element.
/// </remarks>
internal static class Xpath3Engine
{
    #region *** Constants    ***

    // Matches the "." and ".." steps that open a locator, such as "./.." in "./..//Button". A step must end at a
    // separator or at the end of the locator, so the decimal number ".5" is left for the XPath compiler.
    private static readonly Regex RelativeStepsExpression = new(
        pattern: @"^\.{1,2}(?:\/\.{1,2})*(?=\/|$)",
        options: RegexOptions.CultureInvariant,
        matchTimeout: TimeSpan.FromSeconds(30)
    );

    // Holds one resolver per session so compiled locators are reused by later lookups of that session. The table
    // keeps no session alive: a resolver is released together with the session model that owns it.
    private static readonly ConditionalWeakTable<UiaSessionResponseModel, XPathResolver> Resolvers = [];

    // Names the locator step that keeps the element resolved so far.
    private const string CurrentStep = ".";

    // Tells the caller that a locator made only of "." steps was sent without an element to keep.
    private const string MissingContextReason = "A locator made only of '.' steps needs an element to start from.";

    // Tells the caller that the locator value was empty or held only white space.
    private const string MissingExpressionReason = "An XPath expression is required.";

    #endregion

    #region *** Methods      ***

    /// <summary>
    /// Finds the first element that a locator selects.
    /// </summary>
    /// <param name="session">The session that owns the automation client and the application root.</param>
    /// <param name="contextElement">The cached element the search starts from, or <c>null</c> for the session root.</param>
    /// <param name="xpath">The locator value. A leading <c>/Desktop</c> starts the search at the desktop.</param>
    /// <returns>
    /// The HTTP status, the element when one matched, and the cause when the engine rejected the lookup.
    /// </returns>
    public static (int Status, UiaElementModel ElementModel, string Reason) FindElement(
        UiaSessionResponseModel session,
        UiaElementModel contextElement,
        string xpath
    )
    {
        // Report a locator, element or deadline failure as "not found" with its cause, so a client that waits
        // for an element keeps waiting and a person still reads why nothing matched.
        try
        {
            // Resolve the opening relative steps first, because they can settle the lookup on their own.
            var origin = GetOrigin(session, contextElement, xpath);
            if (origin.Status != StatusCodes.Status200OK)
            {
                return (origin.Status, default, origin.Reason);
            }

            // Return the element named by the steps alone, such as the cached element for a lone ".".
            if (origin.ElementModel != null)
            {
                return (StatusCodes.Status200OK, origin.ElementModel, string.Empty);
            }

            // Stop at the first match, which lets the engine use a native first-match search when it can.
            var resolver = GetResolver(session);
            var isFound = origin.Element.TryFindByXpath(
                xpath: origin.Expression,
                resolver,
                match: out var match
            );

            // Report a plain miss without a cause, because the locator itself was valid.
            if (!isFound)
            {
                return (StatusCodes.Status404NotFound, default, string.Empty);
            }

            // Convert the match only after the search succeeded, because conversion reads the live element.
            var elementModel = ConvertToModel(session, contextElement, element: match);

            return (StatusCodes.Status200OK, elementModel, string.Empty);
        }
        catch (Exception e) when (TestLookupFailure(exception: e))
        {
            return (StatusCodes.Status404NotFound, default, e.Message);
        }
    }

    /// <summary>
    /// Finds every element that a locator selects, in document order.
    /// </summary>
    /// <param name="session">The session that owns the automation client and the application root.</param>
    /// <param name="contextElement">The cached element the search starts from, or <c>null</c> for the session root.</param>
    /// <param name="xpath">The locator value. A leading <c>/Desktop</c> starts the search at the desktop.</param>
    /// <returns>
    /// The matching elements, empty when nothing matched, and the cause when the engine rejected the lookup.
    /// </returns>
    public static (IReadOnlyList<UiaElementModel> Elements, string Reason) FindElements(
        UiaSessionResponseModel session,
        UiaElementModel contextElement,
        string xpath
    )
    {
        // Report a locator, element or deadline failure as an empty result with its cause, which matches the
        // answer the driver always gave for a locator it could not use.
        try
        {
            // Resolve the opening relative steps first, because they can settle the lookup on their own.
            var origin = GetOrigin(session, contextElement, xpath);
            if (origin.Status != StatusCodes.Status200OK)
            {
                return ([], origin.Reason);
            }

            // Return the single element named by the steps alone, such as the parent for a lone "..".
            if (origin.ElementModel != null)
            {
                return ([origin.ElementModel], string.Empty);
            }

            // Keep the order of the engine, which is document order for a path expression.
            var resolver = GetResolver(session);
            var matches = origin.Element.FindAllByXpath(xpath: origin.Expression, resolver);
            var elements = new List<UiaElementModel>();

            // Wrap each match in the driver's model, reusing the cached model for the context element.
            foreach (var match in matches)
            {
                elements.Add(item: ConvertToModel(session, contextElement, element: match));
            }

            return (elements, string.Empty);
        }
        catch (Exception e) when (TestLookupFailure(exception: e))
        {
            return ([], e.Message);
        }
    }

    // Wraps a live match in the driver's element model. A match that is the context element itself returns the
    // cached model, so the caller keeps the identifier it already holds. Nothing is written to the session.
    private static UiaElementModel ConvertToModel(
        UiaSessionResponseModel session,
        UiaElementModel contextElement,
        IUIAutomationElement element
    )
    {
        // Compare by UI Automation identity, because two references can point at the same control.
        var contextNative = contextElement?.UIAutomationElement;
        var isContext = contextNative != null
            && session.Automation.CompareElements(el1: contextNative, el2: element) != 0;

        return isContext
            ? contextElement
            : element.ConvertToElement();
    }

    // Resolves the "." and ".." steps that open a locator and names where the rest of the locator starts.
    // The result carries either a finished element, a starting element with the remaining expression, or the
    // status and cause of a lookup that cannot continue. Nothing is written to the session.
    private static OriginModel GetOrigin(
        UiaSessionResponseModel session,
        UiaElementModel contextElement,
        string xpath
    )
    {
        // Reject an empty locator before any UI Automation call, as the driver always has.
        var expression = (xpath ?? string.Empty).Trim();
        if (expression.Length == 0)
        {
            return new OriginModel
            {
                Reason = MissingExpressionReason,
                Status = StatusCodes.Status400BadRequest
            };
        }

        // Start below the cached element when the caller sent one, otherwise at the root of the session.
        var contextNative = contextElement?.UIAutomationElement;
        var current = contextNative ?? session.ApplicationRoot;
        if (current == null)
        {
            return new OriginModel
            {
                Status = StatusCodes.Status404NotFound
            };
        }

        // Hand a locator without opening relative steps to the engine unchanged.
        var steps = RelativeStepsExpression.Match(input: expression).Value;
        if (steps.Length == 0)
        {
            return new OriginModel
            {
                Element = current,
                Expression = expression,
                Status = StatusCodes.Status200OK
            };
        }

        // Walk each parent step on the raw tree, the view the driver has always used for "..", so a step can
        // leave the window. The top of the tree has no parent, which is reported as not found.
        var isMoved = false;
        foreach (var step in steps.Split(separator: '/').Where(step => !step.Equals(CurrentStep)))
        {
            current = session.Automation.RawViewWalker.GetParentElement(current);
            isMoved = true;

            if (current == null)
            {
                return new OriginModel
                {
                    Status = StatusCodes.Status404NotFound
                };
            }
        }

        // Search the rest of the locator from the element the steps reached. The leading "." keeps the search
        // below that element in every engine mode.
        var path = expression[steps.Length..];
        if (path.Length > 0)
        {
            return new OriginModel
            {
                Element = current,
                Expression = CurrentStep + path,
                Status = StatusCodes.Status200OK
            };
        }

        // A locator made only of "." steps names the cached element, so it needs one to return.
        if (!isMoved && contextNative == null)
        {
            return new OriginModel
            {
                Reason = MissingContextReason,
                Status = StatusCodes.Status400BadRequest
            };
        }

        // Keep the cached model for "." so its identifier survives, and wrap a parent in a new model.
        var elementModel = isMoved
            ? current.ConvertToElement()
            : contextElement;

        return new OriginModel
        {
            ElementModel = elementModel,
            Status = StatusCodes.Status200OK
        };
    }

    // Returns the resolver of a session, creating it on the first lookup. The table makes the creation safe
    // when several requests of one session arrive together.
    private static XPathResolver GetResolver(UiaSessionResponseModel session)
    {
        return Resolvers.GetValue(key: session, createValueCallback: NewResolver);
    }

    // Creates the resolver of a session on the session's own automation client, in the mode that keeps the
    // driver's locator scope. The session timeout bounds one lookup and is read once, when the resolver is created.
    private static XPathResolver NewResolver(UiaSessionResponseModel session)
    {
        // Fall back to the engine default when the session carries no usable timeout.
        var defaults = new XPathResolverOptions();
        var timeout = session.Timeout > TimeSpan.Zero
            ? session.Timeout
            : defaults.Timeout;
        var options = new XPathResolverOptions
        {
            Mode = XPathModes.Compatibility,
            Timeout = timeout
        };

        return new XPathResolver(automation: session.Automation, options);
    }

    // Tells whether an exception is a lookup outcome the driver reports as "not found" with a cause: a locator
    // the engine rejects, an element that no longer exists, or a lookup that ran past its deadline.
    // Every other exception is a server fault and keeps propagating.
    private static bool TestLookupFailure(Exception exception)
    {
        return exception is InvalidSelectorException or StaleElementReferenceException or TimeoutException;
    }

    #endregion

    #region *** Nested Types ***

    // Carries the outcome of resolving the relative steps that open a locator.
    private sealed class OriginModel
    {
        // Gets the element the rest of the locator is searched from. Null when the steps settled the lookup.
        public IUIAutomationElement Element { get; init; }

        // Gets the finished result when the locator held only relative steps. Null when a search must follow.
        public UiaElementModel ElementModel { get; init; }

        // Gets the expression to run from the element. Null when the steps settled the lookup.
        public string Expression { get; init; }

        // Gets the cause of a lookup that cannot continue. Empty for success and for a plain miss.
        public string Reason { get; init; } = string.Empty;

        // Gets the HTTP status of the step resolution. Only 200 lets the lookup continue.
        public int Status { get; init; }
    }

    #endregion
}

/*
 * Copyright 2026 Google LLC
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *      https://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

using System;
using System.Net;
using System.Net.Http;
using Google.GenAI.Interactions.Models.Errors;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Google.GenAI.Tests;

[TestClass]
public class InteractionsUnifiedExceptionsTest
{
    [TestMethod]
    public void NativeExceptions_ExposeCauseCarryingConstructors()
    {
        var cause = new InvalidOperationException("origin");

        var api = new ApiException("boom", 400, "BAD_REQUEST", cause);
        var client = new ClientError("slow down", 429, "RESOURCE_EXHAUSTED", cause);
        var server = new ServerError("kaboom", 500, "INTERNAL", cause);

        Assert.AreSame(cause, api.InnerException);
        Assert.AreSame(cause, client.InnerException);
        Assert.AreSame(cause, server.InnerException);

        Assert.AreEqual(400, api.StatusCode);
        Assert.AreEqual("BAD_REQUEST", api.Status);
        Assert.AreEqual(429, client.StatusCode);
        Assert.AreEqual("RESOURCE_EXHAUSTED", client.Status);
        Assert.AreEqual(500, server.StatusCode);
        Assert.AreEqual("INTERNAL", server.Status);
    }

    [TestMethod]
    public void InteractionsCarriers_RemainReparentedOntoNativeTree()
    {
        Assert.IsTrue(
            typeof(ClientError).IsAssignableFrom(typeof(InteractionsClientError)),
            "InteractionsClientError must extend native ClientError");
        Assert.IsTrue(
            typeof(ServerError).IsAssignableFrom(typeof(InteractionsServerError)),
            "InteractionsServerError must extend native ServerError");
        Assert.IsTrue(
            typeof(ApiException).IsAssignableFrom(typeof(InteractionsApiException)),
            "InteractionsApiException must extend native ApiException");
        Assert.IsTrue(
            typeof(InteractionsApiException).IsAssignableFrom(typeof(ResponseValidationException)),
            "ResponseValidationException must extend InteractionsApiException");

        // All Interactions exception types inherit from Google.GenAI.ApiException
        Assert.IsTrue(typeof(ApiException).IsAssignableFrom(typeof(InteractionsClientError)));
        Assert.IsTrue(typeof(ApiException).IsAssignableFrom(typeof(InteractionsServerError)));
        Assert.IsTrue(typeof(ApiException).IsAssignableFrom(typeof(CreateInteractionClientError)));
        Assert.IsTrue(typeof(ApiException).IsAssignableFrom(typeof(CreateInteractionServerError)));
    }

    [TestMethod]
    public void CatchApiException_CatchesInteractionsErrorsAndPreservesContext()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "https://example.com/v1/interactions");
        var response = new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            ReasonPhrase = "Bad Request"
        };
        const string body = "{\"error\": \"invalid_argument\"}";

        var interactionsApiEx = new InteractionsApiException("API error occurred", request, response, body);

        ApiException? caught = null;
        try
        {
            throw interactionsApiEx;
        }
        catch (ApiException ex)
        {
            caught = ex;
        }

        Assert.IsNotNull(caught);
        Assert.AreEqual(400, caught.StatusCode);
        Assert.AreEqual("Bad Request", caught.Status);
        Assert.IsInstanceOfType(caught, typeof(InteractionsApiException));

        var typed = (InteractionsApiException)caught;
        Assert.AreSame(request, typed.Request);
        Assert.AreSame(response, typed.Response);
        Assert.AreEqual(body, typed.Body);
    }

    [TestMethod]
    public void InteractionsExceptions_ToStringPreservesStackTraceAndInnerException()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "https://example.com/v1/interactions");
        var response = new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            ReasonPhrase = "Bad Request"
        };
        const string body = "{\"error\": \"invalid_argument\"}";
        var inner = new InvalidOperationException("root cause");

        void ThrowApi() => throw new InteractionsApiException("API error occurred", request, response, body, inner);
        void ThrowClient() => throw new CreateInteractionClientError(
            new CreateInteractionClientErrorPayload(),
            request,
            response,
            body);
        void ThrowServer() => throw new CreateInteractionServerError(
            new CreateInteractionServerErrorPayload(),
            request,
            response,
            body);

        foreach (var (name, action) in new (string, Action)[]
        {
            (nameof(ThrowApi), ThrowApi),
            (nameof(ThrowClient), ThrowClient),
            (nameof(ThrowServer), ThrowServer),
        })
        {
            Exception? caught = null;
            try
            {
                action();
            }
            catch (ApiException ex)
            {
                caught = ex;
            }

            Assert.IsNotNull(caught, $"{name} should throw an ApiException");
            var formatted = caught.ToString();
            StringAssert.Contains(formatted, name, $"{name}: ToString() must include stack trace frame");
            StringAssert.Contains(formatted, body, $"{name}: ToString() must include response body");
            if (name == nameof(ThrowApi))
            {
                StringAssert.Contains(formatted, "root cause", "ToString() must include inner exception");
            }
        }
    }
}

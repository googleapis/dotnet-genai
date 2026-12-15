using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Google.GenAI.Tests;

[TestClass]
public class InteractionsClientTest
{
    [TestMethod]
    public void Client_WithoutRetryOptions_LeavesInteractionsRetryConfigNull()
    {
        var client = new Client(apiKey: "test-key");
        Assert.IsNull(client.GetInteractionsClient().SDKConfiguration.RetryConfig);
    }

    [TestMethod]
    public void Client_WithCustomRetryOptions_MapsFieldsToInteractionsRetryConfig()
    {
        var httpOptions = new Types.HttpOptions
        {
            RetryOptions = new Types.HttpRetryOptions
            {
                Attempts = 3,
                InitialDelay = 2.5,
                MaxDelay = 30.0,
                ExpBase = 3.0,
            }
        };
        var client = new Client(apiKey: "test-key", httpOptions: httpOptions);
        var retryConfig = client.GetInteractionsClient().SDKConfiguration.RetryConfig;

        Assert.IsNotNull(retryConfig);
        Assert.AreEqual(Google.GenAI.Interactions.Utils.Retries.RetryConfig.RetryStrategy.ATTEMPT_COUNT_BACKOFF, retryConfig.Strategy);
        Assert.AreEqual(2, retryConfig.MaxRetries);
        Assert.IsTrue(retryConfig.RetryConnectionErrors);
        Assert.IsNotNull(retryConfig.Backoff);
        Assert.AreEqual(2500L, retryConfig.Backoff.InitialIntervalMs);
        Assert.AreEqual(30000L, retryConfig.Backoff.MaxIntervalMs);
        Assert.AreEqual(60000L, retryConfig.Backoff.MaxElapsedTimeMs);
        Assert.AreEqual(3.0, retryConfig.Backoff.BaseFactor);
        Assert.AreEqual(0.5, retryConfig.Backoff.JitterFactor);
    }

    [TestMethod]
    public void Client_WithDefaultRetryOptions_UsesExpectedDefaults()
    {
        var httpOptions = new Types.HttpOptions
        {
            RetryOptions = new Types.HttpRetryOptions()
        };
        var client = new Client(apiKey: "test-key", httpOptions: httpOptions);
        var retryConfig = client.GetInteractionsClient().SDKConfiguration.RetryConfig;

        Assert.IsNotNull(retryConfig);
        Assert.AreEqual(4, retryConfig.MaxRetries);
        Assert.IsNotNull(retryConfig.Backoff);
        Assert.AreEqual(1000L, retryConfig.Backoff.InitialIntervalMs);
        Assert.AreEqual(60000L, retryConfig.Backoff.MaxIntervalMs);
        Assert.AreEqual(240000L, retryConfig.Backoff.MaxElapsedTimeMs);
        Assert.AreEqual(2.0, retryConfig.Backoff.BaseFactor);
        Assert.AreEqual(0.5, retryConfig.Backoff.JitterFactor);
    }

    [TestMethod]
    public void Client_WithNegativeDelaysAndZeroAttempts_ClampsToZero()
    {
        var httpOptions = new Types.HttpOptions
        {
            RetryOptions = new Types.HttpRetryOptions
            {
                Attempts = 0,
                InitialDelay = -5.0,
                MaxDelay = -10.0,
            }
        };
        var client = new Client(apiKey: "test-key", httpOptions: httpOptions);
        var retryConfig = client.GetInteractionsClient().SDKConfiguration.RetryConfig;

        Assert.IsNotNull(retryConfig);
        Assert.AreEqual(0, retryConfig.MaxRetries);
        Assert.IsNotNull(retryConfig.Backoff);
        Assert.AreEqual(0L, retryConfig.Backoff.InitialIntervalMs);
        Assert.AreEqual(0L, retryConfig.Backoff.MaxIntervalMs);
        Assert.AreEqual(0L, retryConfig.Backoff.MaxElapsedTimeMs);
        Assert.AreEqual(0.5, retryConfig.Backoff.JitterFactor);
    }
}

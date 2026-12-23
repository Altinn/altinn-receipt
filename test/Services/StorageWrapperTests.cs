using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Altinn.Platform.Receipt.Helpers;
using Altinn.Platform.Receipt.Services.Interfaces;
using Altinn.Platform.Receipt.Tests.Mocks;
using Altinn.Platform.Receipt.Tests.Testdata;
using Altinn.Platform.Storage.Interface.Models;
using Newtonsoft.Json;
using Xunit;

namespace Altinn.Platform.Receipt.Tests.Services;

public class StorageWrapperTests
{
    private const int InstanceOwnerPartyId = 1000;
    private static readonly Guid InstanceGuid = Guid.Parse("1c3a4b9d-cbbe-4146-b370-4164e925812b");

    [Fact]
    public void Constructor_ConfiguresBaseAddressAndDefaultHeaders()
    {
        HttpClient client = new(new RecordingHttpMessageHandler());

        _ = CreateWrapper(client);

        Assert.Equal(WrapperTestSetup.StorageEndpoint, client.BaseAddress.ToString());
        Assert.Equal(
            WrapperTestSetup.SubscriptionKey,
            client.DefaultRequestHeaders.GetValues("Ocp-Apim-Subscription-Key").Single()
        );
        Assert.Contains(client.DefaultRequestHeaders.Accept, accept => accept.MediaType == "application/json");
    }

    [Fact]
    public async Task GetInstance_Ok_ReturnsInstanceAndSendsUserToken()
    {
        Instance expected = Instances.Instance1;
        RecordingHttpMessageHandler handler = new(WrapperTestSetup.JsonResponse(expected));
        StorageWrapper wrapper = CreateWrapper(new HttpClient(handler));

        Instance instance = await wrapper.GetInstance(InstanceOwnerPartyId, InstanceGuid);

        Assert.Equal(expected.Id, instance.Id);
        Assert.Equal(expected.AppId, instance.AppId);
        Assert.Equal(expected.InstanceOwner.PartyId, instance.InstanceOwner.PartyId);
        Assert.Equal(expected.Process.CurrentTask.ElementId, instance.Process.CurrentTask.ElementId);

        HttpRequestMessage request = handler.LastRequest;
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(
            $"{WrapperTestSetup.StorageEndpoint}instances/{InstanceOwnerPartyId}/{InstanceGuid}",
            request.RequestUri.ToString()
        );
        Assert.Equal(WrapperTestSetup.UserToken, request.Headers.Authorization?.Parameter);
        Assert.False(request.Headers.Contains("PlatformAccessToken"));
    }

    [Fact]
    public async Task GetInstance_NotOk_ThrowsPlatformHttpException()
    {
        HttpResponseMessage response = new(HttpStatusCode.InternalServerError);
        StorageWrapper wrapper = CreateWrapper(new HttpClient(new RecordingHttpMessageHandler(response)));

        PlatformHttpException exception = await Assert.ThrowsAsync<PlatformHttpException>(() =>
            wrapper.GetInstance(InstanceOwnerPartyId, InstanceGuid)
        );

        Assert.Same(response, exception.Response);
    }

    [Fact]
    public async Task GetApplication_Ok_ReturnsApplicationAndSendsUserToken()
    {
        Application stored = new()
        {
            Id = "tdd/auth-level-3",
            Org = "tdd",
            Title = new Dictionary<string, string> { { "nb", "Søknad" } },
            DataTypes =
            [
                new DataType
                {
                    Id = "model",
                    AllowedContentTypes = ["application/xml"],
                    MaxCount = 1,
                },
            ],
            PartyTypesAllowed = new PartyTypesAllowed { Person = true },
            ShowFullNationalIdentityNumber = true,
        };

        // Storage writes application metadata with Newtonsoft.Json, so the receipt reads that format.
        HttpResponseMessage response = new(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonConvert.SerializeObject(stored), Encoding.UTF8, "application/json"),
        };
        RecordingHttpMessageHandler handler = new(response);
        StorageWrapper wrapper = CreateWrapper(new HttpClient(handler));

        Application application = await wrapper.GetApplication("tdd", "auth-level-3");

        Assert.Equal(stored.Id, application.Id);
        Assert.True(application.ShowFullNationalIdentityNumber);

        HttpRequestMessage request = handler.LastRequest;
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal($"{WrapperTestSetup.StorageEndpoint}applications/tdd/auth-level-3", request.RequestUri.ToString());
        Assert.Equal(WrapperTestSetup.UserToken, request.Headers.Authorization?.Parameter);
        Assert.False(request.Headers.Contains("PlatformAccessToken"));
    }

    [Fact]
    public async Task GetApplication_NotOk_ThrowsPlatformHttpException()
    {
        HttpResponseMessage response = new(HttpStatusCode.NotFound);
        StorageWrapper wrapper = CreateWrapper(new HttpClient(new RecordingHttpMessageHandler(response)));

        PlatformHttpException exception = await Assert.ThrowsAsync<PlatformHttpException>(() =>
            wrapper.GetApplication("tdd", "auth-level-3")
        );

        Assert.Same(response, exception.Response);
    }

    /// <summary>
    /// The receipt takes org and app from the instance's AppId and decides from the answer whether to show the full
    /// fødselsnummer. Neither part may make the request land on another app's metadata.
    /// </summary>
    [Theory]
    [InlineData("strict\\..\\tdd", "auth-level-3")]
    [InlineData("tdd", "strict\\..\\auth-level-3")]
    [InlineData("tdd", "auth-level-3?x=1")]
    [InlineData("tdd", "auth-level-3#x")]
    public async Task GetApplication_OrgOrAppWithPathCharacters_DoesNotReadAnotherAppsMetadata(string org, string app)
    {
        RecordingHttpMessageHandler handler = new(
            WrapperTestSetup.JsonResponse(new Application { ShowFullNationalIdentityNumber = true })
        );
        StorageWrapper wrapper = CreateWrapper(new HttpClient(handler));

        // Refusing the id is as good as escaping it, so an exception is fine here.
        await Record.ExceptionAsync(() => wrapper.GetApplication(org, app));

        Assert.DoesNotContain(handler.Requests, request =>
            request.RequestUri.AbsolutePath == "/storage/api/v1/applications/tdd/auth-level-3"
        );
    }

    private static StorageWrapper CreateWrapper(HttpClient client) =>
        new(client, WrapperTestSetup.HttpContextAccessor(), WrapperTestSetup.PlatformSettings());
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Threading.Tasks;
using Altinn.Platform.Profile.Models;
using Altinn.Platform.Receipt.Helpers;
using Altinn.Platform.Receipt.Model;
using Altinn.Platform.Receipt.Services.Interfaces;
using Altinn.Platform.Receipt.Tests.Mocks;
using Altinn.Platform.Receipt.Tests.Testdata;
using Altinn.Platform.Storage.Interface.Models;
using AltinnCore.Authentication.Constants;
using AltinnCore.Authentication.JwtCookie;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Newtonsoft.Json;
using Xunit;

namespace Altinn.Platform.Receipt.Tests;

public class ReceiptControllerTests : IClassFixture<WebApplicationFactory<ReceiptController>>
{
    private const string BasePath = "/receipt/api/v1/";

    private readonly WebApplicationFactory<ReceiptController> _factory;
    private readonly Mock<IRegister> _registerMock;
    private readonly Mock<IStorage> _storageMock;
    private readonly Mock<IProfile> _profileMock;
    private readonly Mock<IHttpContextAccessor> _httpContextAccessorMock;

    /// <summary>
    /// Initialises a new instance of the <see cref="ReceiptControllerTests"/> class with the given WebApplicationFactory.
    /// </summary>
    /// <param name="factory">The WebApplicationFactory to use when creating a test server.</param>
    public ReceiptControllerTests(WebApplicationFactory<ReceiptController> factory)
    {
        _factory = factory;
        _registerMock = new Mock<IRegister>();
        _storageMock = new Mock<IStorage>();
        _profileMock = new Mock<IProfile>();
        _httpContextAccessorMock = new Mock<IHttpContextAccessor>();
    }

    [Fact]
    public async Task GetCurrentUser_TC01_AuthenticatedUser()
    {
        _profileMock.Setup(p => p.GetUser(It.IsAny<int>())).ReturnsAsync(UserProfiles.User1);

        HttpClient client = GetTestClient(_registerMock, _storageMock, _profileMock);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GetUserToken(3));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        string url = $"{BasePath}users/current";

        HttpResponseMessage response = await client.GetAsync(url);
        UserProfile actual = JsonConvert.DeserializeObject<UserProfile>(await response.Content.ReadAsStringAsync());

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.IsType<UserProfile>(actual);
        Assert.Equal("123456*****", actual.Party.SSN);
        Assert.Equal("123456*****", actual.Party.Person.SSN);
    }

    [Fact]
    public async Task GetCurrentUser_TC04_AppShowsFullNationalIdentityNumber_StillMasked()
    {
        _profileMock.Setup(p => p.GetUser(It.IsAny<int>())).ReturnsAsync(UserProfiles.User1);
        _storageMock
            .Setup(s => s.GetApplication(It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(new Application { ShowFullNationalIdentityNumber = true });

        HttpClient client = GetTestClient(_registerMock, _storageMock, _profileMock);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GetUserToken(3));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        HttpResponseMessage response = await client.GetAsync($"{BasePath}users/current");
        UserProfile actual = JsonConvert.DeserializeObject<UserProfile>(await response.Content.ReadAsStringAsync());

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("123456*****", actual.Party.SSN);
        Assert.Equal("123456*****", actual.Party.Person.SSN);
    }

    [Fact]
    public async Task GetCurrentUser_TC02_MissingUserClaim()
    {
        HttpClient client = GetTestClient(_registerMock, _storageMock, _profileMock);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GetUserToken(-1));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        string url = $"{BasePath}users/current";

        HttpResponseMessage response = await client.GetAsync(url);
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetCurrentUser_TC03_ServiceThrowsException()
    {
        _profileMock
            .Setup(p => p.GetUser(It.IsAny<int>()))
            .Throws(
                new PlatformHttpException(
                    new HttpResponseMessage { StatusCode = System.Net.HttpStatusCode.Forbidden },
                    string.Empty
                )
            );

        HttpClient client = GetTestClient(_registerMock, _storageMock, _profileMock);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GetUserToken(3));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        string url = $"{BasePath}users/current";

        HttpResponseMessage response = await client.GetAsync(url);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetCurrentUserLanguage_TC01_NoCookie_ReturnsNoContent()
    {
        _profileMock.Setup(p => p.GetUser(It.IsAny<int>())).ReturnsAsync(UserProfiles.User1);

        HttpClient client = GetTestClient(_registerMock, _storageMock, _profileMock);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GetUserToken(3));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        string url = $"{BasePath}users/current/language";

        HttpResponseMessage response = await client.GetAsync(url);

        Assert.Equal(System.Net.HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task GetInstanceIncludeParty_TC01_IncludePartyFalse()
    {
        int instanceOwnerId = 123456;
        Guid instanceGuid = Guid.NewGuid();
        bool includeParty = false;

        _registerMock.Setup(r => r.GetParty(It.IsAny<int>())).ReturnsAsync(Parties.Party1);

        _storageMock.Setup(s => s.GetInstance(It.IsAny<int>(), It.IsAny<Guid>())).ReturnsAsync(Instances.Instance1);

        HttpClient client = GetTestClient(_registerMock, _storageMock, _profileMock);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GetUserToken(3));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        string url = $"{BasePath}instances/{instanceOwnerId}/{instanceGuid}?includeParty={includeParty}";

        HttpResponseMessage response = await client.GetAsync(url);
        ExtendedInstance actual = JsonConvert.DeserializeObject<ExtendedInstance>(
            await response.Content.ReadAsStringAsync()
        );

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.Null(actual.Party);
        Assert.NotNull(actual.Instance);
        Assert.Equal("tdd/auth-level-3", actual.Instance.AppId);
        Assert.Equal("123456*****", actual.Instance.InstanceOwner.PersonNumber);
    }

    [Fact]
    public async Task GetInstanceIncludeParty_TC02_IncludePartyTrue()
    {
        int instanceOwnerId = 123456;
        Guid instanceGuid = Guid.NewGuid();
        bool includeParty = true;

        _registerMock.Setup(r => r.GetParty(It.IsAny<int>())).ReturnsAsync(Parties.Party1);

        _storageMock.Setup(s => s.GetInstance(It.IsAny<int>(), It.IsAny<Guid>())).ReturnsAsync(Instances.Instance1);

        HttpClient client = GetTestClient(_registerMock, _storageMock, _profileMock);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GetUserToken(3));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        string url = $"{BasePath}instances/{instanceOwnerId}/{instanceGuid}?includeParty={includeParty}";

        HttpResponseMessage response = await client.GetAsync(url);
        ExtendedInstance actual = JsonConvert.DeserializeObject<ExtendedInstance>(
            await response.Content.ReadAsStringAsync()
        );

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(actual.Party);
        Assert.NotNull(actual.Instance);
        Assert.Equal("tdd/auth-level-3", actual.Instance.AppId);
        Assert.Equal(Parties.Party1.PartyTypeName, actual.Party.PartyTypeName);
        Assert.Equal("123456*****", actual.Party.SSN);
        Assert.Equal("123456*****", actual.Instance.InstanceOwner.PersonNumber);
        Assert.Equal("123456*****", actual.Party.Person.SSN);
    }

    [Fact]
    public async Task GetInstanceIncludeParty_TC03_IncludePartyNotIcnluded()
    {
        int instanceOwnerId = 123456;
        Guid instanceGuid = Guid.NewGuid();

        _registerMock.Setup(r => r.GetParty(It.IsAny<int>())).ReturnsAsync(Parties.Party1);

        _storageMock.Setup(s => s.GetInstance(It.IsAny<int>(), It.IsAny<Guid>())).ReturnsAsync(Instances.Instance1);

        HttpClient client = GetTestClient(_registerMock, _storageMock, _profileMock);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GetUserToken(3));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        string url = $"{BasePath}instances/{instanceOwnerId}/{instanceGuid}";

        HttpResponseMessage response = await client.GetAsync(url);
        ExtendedInstance actual = JsonConvert.DeserializeObject<ExtendedInstance>(
            await response.Content.ReadAsStringAsync()
        );

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.Null(actual.Party);
        Assert.NotNull(actual.Instance);
        Assert.Equal("tdd/auth-level-3", actual.Instance.AppId);
        Assert.Equal("123456*****", actual.Instance.InstanceOwner.PersonNumber);
    }

    [Fact]
    public async Task GetInstanceIncludeParty_TC04_StorageThrowsException()
    {
        int instanceOwnerId = 123456;
        Guid instanceGuid = Guid.NewGuid();

        _storageMock
            .Setup(s => s.GetInstance(It.IsAny<int>(), It.IsAny<Guid>()))
            .Throws(
                new PlatformHttpException(
                    new HttpResponseMessage { StatusCode = System.Net.HttpStatusCode.InternalServerError },
                    string.Empty
                )
            );

        HttpClient client = GetTestClient(_registerMock, _storageMock, _profileMock);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GetUserToken(3));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        string url = $"{BasePath}instances/{instanceOwnerId}/{instanceGuid}";

        HttpResponseMessage response = await client.GetAsync(url);

        Assert.Equal(System.Net.HttpStatusCode.InternalServerError, response.StatusCode);
    }

    [Fact]
    public async Task GetInstanceIncludeParty_TC05_RegisterThrowsException()
    {
        int instanceOwnerId = 123456;
        Guid instanceGuid = Guid.NewGuid();
        bool includeParty = true;

        _registerMock
            .Setup(r => r.GetParty(It.IsAny<int>()))
            .Throws(
                new PlatformHttpException(
                    new HttpResponseMessage { StatusCode = System.Net.HttpStatusCode.NotFound },
                    string.Empty
                )
            );

        _storageMock.Setup(s => s.GetInstance(It.IsAny<int>(), It.IsAny<Guid>())).ReturnsAsync(Instances.Instance1);

        HttpClient client = GetTestClient(_registerMock, _storageMock, _profileMock);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GetUserToken(3));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        string url = $"{BasePath}instances/{instanceOwnerId}/{instanceGuid}?includeParty={includeParty}";

        HttpResponseMessage response = await client.GetAsync(url);
        Assert.Equal(System.Net.HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetInstanceIncludeParty_TC06_AppShowsFullNationalIdentityNumber_NotMasked(bool includeParty)
    {
        _registerMock.Setup(r => r.GetParty(It.IsAny<int>())).ReturnsAsync(Parties.Party1);
        _storageMock.Setup(s => s.GetInstance(It.IsAny<int>(), It.IsAny<Guid>())).ReturnsAsync(Instances.Instance1);
        _storageMock
            .Setup(s => s.GetApplication("tdd", "auth-level-3"))
            .ReturnsAsync(new Application { ShowFullNationalIdentityNumber = true });

        HttpResponseMessage response = await GetInstance(includeParty);
        ExtendedInstance actual = JsonConvert.DeserializeObject<ExtendedInstance>(
            await response.Content.ReadAsStringAsync()
        );

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("12345678901", actual.Instance.InstanceOwner.PersonNumber);
        if (includeParty)
        {
            Assert.Equal("12345678901", actual.Party.SSN);
            Assert.Equal("12345678901", actual.Party.Person.SSN);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(null)]
    public async Task GetInstanceIncludeParty_TC07_AppDoesNotShowFullNationalIdentityNumber_Masked(bool? showFull)
    {
        _registerMock.Setup(r => r.GetParty(It.IsAny<int>())).ReturnsAsync(Parties.Party1);
        _storageMock.Setup(s => s.GetInstance(It.IsAny<int>(), It.IsAny<Guid>())).ReturnsAsync(Instances.Instance1);
        _storageMock
            .Setup(s => s.GetApplication("tdd", "auth-level-3"))
            .ReturnsAsync(new Application { ShowFullNationalIdentityNumber = showFull });

        HttpResponseMessage response = await GetInstance(includeParty: true);

        await AssertMasked(response);
    }

    [Theory]
    [InlineData(System.Net.HttpStatusCode.NotFound)]
    [InlineData(System.Net.HttpStatusCode.InternalServerError)]
    public async Task GetInstanceIncludeParty_TC08_StorageAnswersApplicationError_Masked(
        System.Net.HttpStatusCode statusCode
    )
    {
        _registerMock.Setup(r => r.GetParty(It.IsAny<int>())).ReturnsAsync(Parties.Party1);
        _storageMock.Setup(s => s.GetInstance(It.IsAny<int>(), It.IsAny<Guid>())).ReturnsAsync(Instances.Instance1);
        _storageMock
            .Setup(s => s.GetApplication(It.IsAny<string>(), It.IsAny<string>()))
            .ThrowsAsync(new PlatformHttpException(new HttpResponseMessage(statusCode), string.Empty));

        HttpResponseMessage response = await GetInstance(includeParty: true);

        await AssertMasked(response);
    }

    [Fact]
    public async Task GetInstanceIncludeParty_TC09_ApplicationCallThrows_Masked()
    {
        _registerMock.Setup(r => r.GetParty(It.IsAny<int>())).ReturnsAsync(Parties.Party1);
        _storageMock.Setup(s => s.GetInstance(It.IsAny<int>(), It.IsAny<Guid>())).ReturnsAsync(Instances.Instance1);
        _storageMock
            .Setup(s => s.GetApplication(It.IsAny<string>(), It.IsAny<string>()))
            .ThrowsAsync(new HttpRequestException("Storage is unreachable"));

        HttpResponseMessage response = await GetInstance(includeParty: true);

        await AssertMasked(response);
    }

    [Fact]
    public async Task GetInstanceIncludeParty_TC10_AppIdNotOrgSlashApp_MaskedWithoutReadingApplication()
    {
        Instance instance = Instances.Instance1;
        instance.AppId = "auth-level-3";
        _registerMock.Setup(r => r.GetParty(It.IsAny<int>())).ReturnsAsync(Parties.Party1);
        _storageMock.Setup(s => s.GetInstance(It.IsAny<int>(), It.IsAny<Guid>())).ReturnsAsync(instance);
        _storageMock
            .Setup(s => s.GetApplication(It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(new Application { ShowFullNationalIdentityNumber = true });

        HttpResponseMessage response = await GetInstance(includeParty: true);

        await AssertMasked(response);
        _storageMock.Verify(s => s.GetApplication(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task GetAttachmentGroupsToHide_TC01_ReturnsContent()
    {
        _profileMock.Setup(p => p.GetUser(It.IsAny<int>())).ReturnsAsync(UserProfiles.User1);

        HttpClient client = GetTestClient(_registerMock, _storageMock, _profileMock);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GetUserToken(3));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        string url = $"{BasePath}application/attachmentgroupstohide";

        HttpResponseMessage response = await client.GetAsync(url);
        string actual = await response.Content.ReadAsStringAsync();
        string expected =
            "{\"attachmentgroupstohide\":\"group.formdatahtml;group.formdatasource;group.signaturesource;group.paymentsource;group.activities\"}";

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(expected, actual);
    }

    private async Task<HttpResponseMessage> GetInstance(bool includeParty)
    {
        HttpClient client = GetTestClient(_registerMock, _storageMock, _profileMock);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GetUserToken(3));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return await client.GetAsync($"{BasePath}instances/123456/{Guid.NewGuid()}?includeParty={includeParty}");
    }

    private static async Task AssertMasked(HttpResponseMessage response)
    {
        ExtendedInstance actual = JsonConvert.DeserializeObject<ExtendedInstance>(
            await response.Content.ReadAsStringAsync()
        );

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("123456*****", actual.Instance.InstanceOwner.PersonNumber);
        Assert.Equal("123456*****", actual.Party.SSN);
        Assert.Equal("123456*****", actual.Party.Person.SSN);
    }

    private static string GetUserToken(int userId)
    {
        List<Claim> claims = new List<Claim>();
        string issuer = "www.altinn.no";

        if (userId != -1)
        {
            claims.Add(new Claim(AltinnCoreClaimTypes.UserId, userId.ToString(), ClaimValueTypes.String, issuer));
        }

        claims.Add(new Claim(AltinnCoreClaimTypes.UserName, "UserOne", ClaimValueTypes.String, issuer));
        claims.Add(
            new Claim(AltinnCoreClaimTypes.PartyID, (userId + 5000).ToString(), ClaimValueTypes.Integer32, issuer)
        );
        claims.Add(new Claim(AltinnCoreClaimTypes.AuthenticateMethod, "Mock", ClaimValueTypes.String, issuer));
        claims.Add(new Claim(AltinnCoreClaimTypes.AuthenticationLevel, "2", ClaimValueTypes.Integer32, issuer));

        ClaimsIdentity identity = new ClaimsIdentity("mock");
        identity.AddClaims(claims);
        ClaimsPrincipal principal = new ClaimsPrincipal(identity);
        string token = JwtTokenMock.GenerateToken(principal);

        return token;
    }

    private HttpClient GetTestClient(
        Mock<IRegister> registerMock,
        Mock<IStorage> storageMock,
        Mock<IProfile> profileMock
    )
    {
        string projectDir = Directory.GetCurrentDirectory();
        string configPath = Path.Combine($"{projectDir}", "appsettings.json");

        HttpClient client = _factory
            .WithWebHostBuilder(builder =>
            {
                builder
                    .ConfigureTestServices(services =>
                    {
                        services.AddSingleton(registerMock.Object);
                        services.AddSingleton(storageMock.Object);
                        services.AddSingleton(profileMock.Object);
                        services.AddSingleton<
                            IPostConfigureOptions<JwtCookieOptions>,
                            JwtCookiePostConfigureOptionsStub
                        >();
                    })
                    .ConfigureAppConfiguration(
                        (context, conf) =>
                        {
                            conf.AddJsonFile(configPath);
                        }
                    );
            })
            .CreateClient();

        return client;
    }
}

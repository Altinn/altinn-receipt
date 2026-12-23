using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Altinn.Platform.Receipt.Configuration;
using Altinn.Platform.Receipt.Extensions;
using Altinn.Platform.Receipt.Helpers;
using Altinn.Platform.Storage.Interface.Models;
using AltinnCore.Authentication.Utils;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Altinn.Platform.Receipt.Services.Interfaces
{
    /// <summary>
    /// Wrapper for Altinn Platform Storage services
    /// </summary>
    public class StorageWrapper : IStorage
    {
        private readonly HttpClient _client;
        private readonly IHttpContextAccessor _contextAccessor;

        /// <summary>
        /// Initializes a new instance of the <see cref="StorageWrapper"/> class
        /// </summary>
        public StorageWrapper(
            HttpClient httpClient,
            IHttpContextAccessor httpContextAccessor,
            IOptions<PlatformSettings> platformSettings
        )
        {
            httpClient.BaseAddress = new Uri(platformSettings.Value.ApiStorageEndpoint);
            httpClient.DefaultRequestHeaders.Add(
                platformSettings.Value.SubscriptionKeyHeaderName,
                platformSettings.Value.SubscriptionKey
            );
            httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            _client = httpClient;
            _contextAccessor = httpContextAccessor;
        }

        /// <inheritdoc/>
        public Task<Instance> GetInstance(int instanceOwnerId, Guid instanceGuid)
        {
            return Get<Instance>($"instances/{instanceOwnerId}/{instanceGuid}");
        }

        /// <inheritdoc/>
        public Task<Application> GetApplication(string org, string app)
        {
            // Escaped, so that path characters in an app id can't make the URL point at another app
            return Get<Application>($"applications/{Uri.EscapeDataString(org)}/{Uri.EscapeDataString(app)}");
        }

        private async Task<T> Get<T>(string url)
        {
            string token = JwtTokenUtil.GetTokenFromContext(_contextAccessor.HttpContext, "AltinnStudioRuntime");

            HttpResponseMessage response = await _client.GetAsync(token, url);

            if (response.StatusCode == System.Net.HttpStatusCode.OK)
            {
                return await response.Content.ReadFromJsonAsync<T>(JsonSerializerOptionsProvider.Options);
            }

            throw new PlatformHttpException(response, string.Empty);
        }
    }
}

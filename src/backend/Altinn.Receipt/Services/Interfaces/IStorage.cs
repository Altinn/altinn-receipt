using System;
using System.Threading.Tasks;
using Altinn.Platform.Storage.Interface.Models;

namespace Altinn.Platform.Receipt.Services.Interfaces
{
    /// <summary>
    /// Interface for the Altinn Platform Storage services
    /// </summary>
    public interface IStorage
    {
        /// <summary>
        /// Gets an instances based onthe properties of the instanceId
        /// </summary>
        /// <param name="instanceOwnerId">The instance owner id</param>
        /// <param name="instanceGuid">Unique id to identify the instance</param>
        /// <returns></returns>
        public Task<Instance> GetInstance(int instanceOwnerId, Guid instanceGuid);

        /// <summary>
        /// Gets the metadata of an application
        /// </summary>
        /// <param name="org">The organisation that owns the application</param>
        /// <param name="app">The name of the application</param>
        /// <returns>The application metadata</returns>
        public Task<Application> GetApplication(string org, string app);
    }
}

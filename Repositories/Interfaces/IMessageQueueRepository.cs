using System;
using System.Threading.Tasks;

namespace Repositories.Interfaces
{
    public interface IMessageQueueRepository
    {
        #region Functions

        void EnsureTopologyDeclared();

        Task PublishEventAsync(string routingKey, object payload);

        #endregion
    }
}
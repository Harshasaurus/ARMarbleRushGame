using System;
using System.Collections.Generic;

namespace MarbleCraft.Core
{
    /// <summary>Explicit scoped dependency container replacing static singletons and FindObjectOfType.</summary>
    public sealed class ServiceRegistry
    {
        private readonly Dictionary<Type, object> _services = new Dictionary<Type, object>(16);

        /// <summary>Registers a concrete instance against interface or type TService.</summary>
        public void Register<TService>(TService instance) where TService : class
        {
            if (instance == null)
            {
                throw new ArgumentNullException(nameof(instance));
            }

            _services[typeof(TService)] = instance;
        }

        /// <summary>Resolves a required registered service or throws if missing.</summary>
        public TService Resolve<TService>() where TService : class
        {
            if (_services.TryGetValue(typeof(TService), out object service))
            {
                return (TService)service;
            }

            throw new InvalidOperationException($"Service not registered: {typeof(TService).FullName}");
        }

        /// <summary>Attempts to resolve an optional service without throwing.</summary>
        public bool TryResolve<TService>(out TService service) where TService : class
        {
            if (_services.TryGetValue(typeof(TService), out object raw) && raw is TService typed)
            {
                service = typed;
                return true;
            }

            service = null;
            return false;
        }

        /// <summary>Unregisters a service type.</summary>
        public void Unregister<TService>() where TService : class
        {
            _services.Remove(typeof(TService));
        }

        /// <summary>Clears all registered services.</summary>
        public void Clear()
        {
            _services.Clear();
        }
    }
}

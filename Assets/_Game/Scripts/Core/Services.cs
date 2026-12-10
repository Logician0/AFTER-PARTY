using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>
    /// Explicit service locator (Bible 4.5): the only allowed global access to systems such as
    /// the cutscene player or story state. Services register on Awake and unregister on destroy.
    /// </summary>
    public static class Services
    {
        static readonly Dictionary<Type, object> s_Services = new Dictionary<Type, object>();

        public static void Register<T>(T service) where T : class => s_Services[typeof(T)] = service;

        public static void Unregister<T>(T service) where T : class
        {
            if (s_Services.TryGetValue(typeof(T), out object current) && ReferenceEquals(current, service))
                s_Services.Remove(typeof(T));
        }

        public static T Get<T>() where T : class =>
            s_Services.TryGetValue(typeof(T), out object service) ? (T)service : null;

        public static bool TryGet<T>(out T service) where T : class
        {
            service = Get<T>();
            return service != null;
        }

        public static void Clear() => s_Services.Clear();
    }
}

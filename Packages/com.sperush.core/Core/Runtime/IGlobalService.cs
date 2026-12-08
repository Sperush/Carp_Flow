namespace Sperush
{
    public interface IGlobalService<out T> where T : class
    {
        public static T Instance
        {
            get
            {
                if (!ServiceLocator.Global.TryGet<T>(out var result))
                {
                    Debugger.LogError($"{typeof(T).Name} is null!, please make sure you have implemented the service.");
                    return null;
                }

                return result;
            }
        }
        
        public static bool TryGet(out T service) => ServiceLocator.Global.TryGet(out service);
        public static bool Exist => ServiceLocator.Global.TryGet<T>(out _);

        public static void Set(T service) => ServiceLocator.Global.Register(service);
    }
}
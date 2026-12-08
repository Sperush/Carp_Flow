namespace Sperush
{
    public interface IEvent
    {
    }

    public struct TestEvent : IEvent
    {
    }

    public struct PlayerEvent : IEvent
    {
        public int health;
        public int mana;
    }

    public static class IEventExtension
    {
        public static void Raise<T>(this T @event) where T : IEvent
        {
            EventBus<T>.Raise(@event);
        }

        public static void Listen<T>(this EventBinding<T> binding) where T : IEvent
        {
            EventBus<T>.Register(binding);
        }

        public static void UnListen<T>(this EventBinding<T> binding) where T : IEvent
        {
            EventBus<T>.Deregister(binding);
        }
    }
}
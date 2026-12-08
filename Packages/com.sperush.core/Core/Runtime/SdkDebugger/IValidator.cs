namespace Sperush
{
    public interface IValidatorService<T> : IValidatorT<T> where T : class
    {
        bool IValidator.IsValid => ServiceLocator.Global.TryGet<T>(out _);
    }

    public interface IValidatorT<T> : IValidator where T : class
    {
        string IValidator.Name => typeof(T).Name;
    }

    public interface IValidator
    {
        EValidatorLevel Level { get; }
        string Name { get; }
        bool IsValid { get; }
    }

    public enum EValidatorLevel
    {
        None,
        Warning,
        Error,
    }
}
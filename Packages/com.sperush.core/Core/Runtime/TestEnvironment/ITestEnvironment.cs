namespace Sperush
{
    public interface ITestEnvironment : IGlobalService<ITestEnvironment>
    {
        bool IsTestEnvironment { get; }
    }

    public static class TestEnvironment
    {
        internal static bool IsTestEnvironment => ITestEnvironment.Exist && ITestEnvironment.Instance.IsTestEnvironment;
    }
}
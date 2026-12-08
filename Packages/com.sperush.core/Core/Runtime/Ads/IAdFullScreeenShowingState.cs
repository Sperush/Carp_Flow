namespace Sperush
{
    public interface IAdFullScreenShowingState : IGlobalService<IAdFullScreenShowingState>
    {
        bool IsShowing { get; }
    }
}
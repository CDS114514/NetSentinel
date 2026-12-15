namespace NetSentinel.Services;

public sealed class UserInputException : Exception
{
    public UserInputException(string message) : base(message)
    {
    }
}

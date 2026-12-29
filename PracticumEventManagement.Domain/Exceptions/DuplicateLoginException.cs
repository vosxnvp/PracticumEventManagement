namespace PracticumEventManagement.Domain.Exceptions;

public sealed class DuplicateLoginException : ValidationException
{
    public DuplicateLoginException()
        : base("This login is already registered.")
    {
    }
}

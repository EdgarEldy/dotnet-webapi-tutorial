namespace DotnetWebApiTutorial.Exceptions;

public class ResourceNotFoundException(string message) : Exception(message)
{
}

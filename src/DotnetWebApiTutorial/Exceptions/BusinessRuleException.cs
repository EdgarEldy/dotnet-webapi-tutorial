namespace DotnetWebApiTutorial.Exceptions;

public class BusinessRuleException(string message) : Exception(message)
{
}

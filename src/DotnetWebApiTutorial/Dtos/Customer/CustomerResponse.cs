namespace DotnetWebApiTutorial.Dtos.Customer;

public record CustomerResponse(long Id, string FirstName, string LastName, string Telephone, string Email, string Address);

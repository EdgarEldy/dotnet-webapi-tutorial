namespace DotnetWebApiTutorial.Dtos.Customer;

public record CustomerRequest(string FirstName, string LastName, string Telephone, string Email, string Address);

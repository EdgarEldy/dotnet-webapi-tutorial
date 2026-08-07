using DotnetWebApiTutorial.Dtos.Customer;
using DotnetWebApiTutorial.Exceptions;
using DotnetWebApiTutorial.Mapping;
using DotnetWebApiTutorial.Models;
using DotnetWebApiTutorial.Repositories.Interfaces;
using DotnetWebApiTutorial.Services.Implementations;
using Mapster;
using MapsterMapper;
using Moq;

namespace DotnetWebApiTutorial.Tests.Services;

public class CustomerServiceTests
{
    private readonly Mock<ICustomerRepository> _repositoryMock = new();
    private readonly CustomerService _sut;

    public CustomerServiceTests()
    {
        var config = new TypeAdapterConfig();
        MapsterConfig.RegisterMappings(config);
        IMapper mapper = new Mapper(config);

        _sut = new CustomerService(_repositoryMock.Object, mapper);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsPaginatedMappedResults()
    {
        var customers = new List<Customer>
        {
            new() { Id = 1, FirstName = "Ada", LastName = "Lovelace", Telephone = "555-0001", Email = "ada@example.com", Address = "1 Analytical Engine Way" },
            new() { Id = 2, FirstName = "Alan", LastName = "Turing", Telephone = "555-0002", Email = "alan@example.com", Address = "2 Bletchley Park" },
        };
        _repositoryMock
            .Setup(r => r.GetAllAsync(2, 5, null))
            .ReturnsAsync((customers, 12));

        var result = await _sut.GetAllAsync(2, 5, null);

        Assert.Equal(2, result.Items.Count);
        Assert.Equal(1, result.Items[0].Id);
        Assert.Equal("Ada", result.Items[0].FirstName);
        Assert.Equal(2, result.Items[1].Id);
        Assert.Equal("Turing", result.Items[1].LastName);
        Assert.Equal(2, result.Page);
        Assert.Equal(5, result.PageSize);
        Assert.Equal(12, result.TotalCount);
        Assert.Equal(3, result.TotalPages);
        _repositoryMock.Verify(r => r.GetAllAsync(2, 5, null), Times.Once);
    }

    [Fact]
    public async Task GetAllAsync_PassesSearchTermThroughToRepository()
    {
        var customers = new List<Customer>
        {
            new() { Id = 1, FirstName = "Ada", LastName = "Lovelace", Telephone = "555-0001", Email = "ada@example.com", Address = "1 Analytical Engine Way" },
        };
        _repositoryMock
            .Setup(r => r.GetAllAsync(1, 10, "ada"))
            .ReturnsAsync((customers, 1));

        var result = await _sut.GetAllAsync(1, 10, "ada");

        Assert.Single(result.Items);
        Assert.Equal("Ada", result.Items[0].FirstName);
        // The search term must reach the repository unchanged — the repository
        // (not the service) owns the case-insensitive filtering behavior.
        _repositoryMock.Verify(r => r.GetAllAsync(1, 10, "ada"), Times.Once);
        _repositoryMock.Verify(r => r.GetAllAsync(1, 10, null), Times.Never);
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsMappedResponse_WhenCustomerExists()
    {
        var customer = new Customer { Id = 1, FirstName = "Ada", LastName = "Lovelace", Telephone = "555-0001", Email = "ada@example.com", Address = "1 Analytical Engine Way" };
        _repositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(customer);

        var result = await _sut.GetByIdAsync(1);

        Assert.Equal(1, result.Id);
        Assert.Equal("Ada", result.FirstName);
        Assert.Equal("Lovelace", result.LastName);
        Assert.Equal("ada@example.com", result.Email);
    }

    [Fact]
    public async Task GetByIdAsync_ThrowsResourceNotFoundException_WhenCustomerDoesNotExist()
    {
        _repositoryMock.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((Customer?)null);

        await Assert.ThrowsAsync<ResourceNotFoundException>(() => _sut.GetByIdAsync(99));
    }

    [Fact]
    public async Task CreateAsync_MapsPersistsAndReturnsMappedResponse()
    {
        var request = new CustomerRequest("Grace", "Hopper", "555-0003", "grace@example.com", "3 Compiler Lane");
        Customer? persisted = null;
        _repositoryMock.Setup(r => r.GetByEmailAsync("grace@example.com")).ReturnsAsync((Customer?)null);
        _repositoryMock
            .Setup(r => r.AddAsync(It.IsAny<Customer>()))
            .Callback<Customer>(c =>
            {
                c.Id = 7;
                persisted = c;
            })
            .Returns(Task.CompletedTask);

        var result = await _sut.CreateAsync(request);

        Assert.NotNull(persisted);
        Assert.Equal("Grace", persisted!.FirstName);
        Assert.Equal("grace@example.com", persisted.Email);
        Assert.Equal(7, result.Id);
        Assert.Equal("Grace", result.FirstName);
        _repositoryMock.Verify(r => r.AddAsync(It.Is<Customer>(c => c.Email == "grace@example.com")), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_ThrowsBusinessRuleException_WhenEmailAlreadyInUse()
    {
        var request = new CustomerRequest("Grace", "Hopper", "555-0003", "duplicate@example.com", "3 Compiler Lane");
        var existing = new Customer { Id = 5, FirstName = "Someone", LastName = "Else", Telephone = "555-9999", Email = "duplicate@example.com", Address = "Elsewhere" };
        _repositoryMock.Setup(r => r.GetByEmailAsync("duplicate@example.com")).ReturnsAsync(existing);

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.CreateAsync(request));

        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<Customer>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_MapsPersistsAndReturnsMappedResponse_WhenCustomerExists()
    {
        var existing = new Customer { Id = 1, FirstName = "Old", LastName = "Name", Telephone = "555-0000", Email = "old@example.com", Address = "Old Address" };
        _repositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(existing);
        _repositoryMock.Setup(r => r.GetByEmailAsync("new@example.com")).ReturnsAsync((Customer?)null);
        _repositoryMock.Setup(r => r.UpdateAsync(It.IsAny<Customer>())).Returns(Task.CompletedTask);

        var result = await _sut.UpdateAsync(1, new CustomerRequest("New", "Name", "555-1111", "new@example.com", "New Address"));

        Assert.Equal(1, result.Id);
        Assert.Equal("New", result.FirstName);
        Assert.Equal("new@example.com", result.Email);
        _repositoryMock.Verify(
            r => r.UpdateAsync(It.Is<Customer>(c => c.Id == 1 && c.FirstName == "New" && c.Email == "new@example.com")),
            Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_ThrowsResourceNotFoundException_WhenCustomerDoesNotExist()
    {
        _repositoryMock.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((Customer?)null);

        await Assert.ThrowsAsync<ResourceNotFoundException>(
            () => _sut.UpdateAsync(99, new CustomerRequest("New", "Name", "555-1111", "new@example.com", "New Address")));

        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<Customer>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_ThrowsBusinessRuleException_WhenEmailBelongsToAnotherCustomer()
    {
        var existing = new Customer { Id = 1, FirstName = "Old", LastName = "Name", Telephone = "555-0000", Email = "old@example.com", Address = "Old Address" };
        var other = new Customer { Id = 2, FirstName = "Other", LastName = "Customer", Telephone = "555-2222", Email = "taken@example.com", Address = "Other Address" };
        _repositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(existing);
        _repositoryMock.Setup(r => r.GetByEmailAsync("taken@example.com")).ReturnsAsync(other);

        await Assert.ThrowsAsync<BusinessRuleException>(
            () => _sut.UpdateAsync(1, new CustomerRequest("Old", "Name", "555-0000", "taken@example.com", "Old Address")));

        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<Customer>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_DoesNotThrow_WhenEmailIsUnchangedAndBelongsToSameCustomer()
    {
        // This is the nuance explicitly called out by the README: updating a
        // customer with the email that already belongs to THEM must not be
        // rejected as a duplicate.
        var existing = new Customer { Id = 1, FirstName = "Ada", LastName = "Lovelace", Telephone = "555-0001", Email = "ada@example.com", Address = "1 Analytical Engine Way" };
        _repositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(existing);
        _repositoryMock.Setup(r => r.GetByEmailAsync("ada@example.com")).ReturnsAsync(existing);
        _repositoryMock.Setup(r => r.UpdateAsync(It.IsAny<Customer>())).Returns(Task.CompletedTask);

        var result = await _sut.UpdateAsync(1, new CustomerRequest("Ada", "Lovelace", "555-0001", "ada@example.com", "Updated Address"));

        Assert.Equal("Updated Address", result.Address);
        _repositoryMock.Verify(
            r => r.UpdateAsync(It.Is<Customer>(c => c.Id == 1 && c.Address == "Updated Address")),
            Times.Once);
    }

    [Fact]
    public async Task DeleteAsync_CallsRepositoryDelete_WhenCustomerExists()
    {
        var existing = new Customer { Id = 1, FirstName = "Ada", LastName = "Lovelace", Telephone = "555-0001", Email = "ada@example.com", Address = "1 Analytical Engine Way" };
        _repositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(existing);
        _repositoryMock.Setup(r => r.DeleteAsync(existing)).Returns(Task.CompletedTask);

        await _sut.DeleteAsync(1);

        _repositoryMock.Verify(r => r.DeleteAsync(existing), Times.Once);
    }

    [Fact]
    public async Task DeleteAsync_ThrowsResourceNotFoundException_WhenCustomerDoesNotExist()
    {
        _repositoryMock.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((Customer?)null);

        await Assert.ThrowsAsync<ResourceNotFoundException>(() => _sut.DeleteAsync(99));

        _repositoryMock.Verify(r => r.DeleteAsync(It.IsAny<Customer>()), Times.Never);
    }
}

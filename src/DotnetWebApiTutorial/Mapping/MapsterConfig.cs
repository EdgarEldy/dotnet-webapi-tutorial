using DotnetWebApiTutorial.Dtos.Category;
using DotnetWebApiTutorial.Dtos.Customer;
using DotnetWebApiTutorial.Dtos.Product;
using Mapster;
using CategoryModel = DotnetWebApiTutorial.Models.Category;
using CustomerModel = DotnetWebApiTutorial.Models.Customer;
using ProductModel = DotnetWebApiTutorial.Models.Product;

namespace DotnetWebApiTutorial.Mapping;

public static class MapsterConfig
{
    public static void RegisterMappings(TypeAdapterConfig config)
    {
        // Property names match 1:1, so these registrations are mostly
        // documentation of intent — Mapster's convention-based mapping would
        // already handle them — but keeping them explicit makes the mapping
        // surface discoverable in one place as more entities are added.
        config.NewConfig<CategoryModel, CategoryResponse>();
        config.NewConfig<CategoryRequest, CategoryModel>();

        config.NewConfig<ProductModel, ProductResponse>();
        config.NewConfig<ProductRequest, ProductModel>();

        config.NewConfig<CustomerModel, CustomerResponse>();
        config.NewConfig<CustomerRequest, CustomerModel>();
    }
}

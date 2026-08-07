using DotnetWebApiTutorial.Dtos.Category;
using Mapster;
using CategoryModel = DotnetWebApiTutorial.Models.Category;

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
    }
}

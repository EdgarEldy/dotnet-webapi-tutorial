using DotnetWebApiTutorial.Dtos.Category;
using DotnetWebApiTutorial.Dtos.Common;
using DotnetWebApiTutorial.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DotnetWebApiTutorial.Controllers;

[ApiController]
[Route("api/v1/categories")]
public class CategoryController(ICategoryService categoryService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PageResponse<CategoryResponse>>>> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10)
    {
        var result = await categoryService.GetAllAsync(page, pageSize);

        return Ok(ApiResponse<PageResponse<CategoryResponse>>.Ok(result, "Categories retrieved successfully"));
    }

    [HttpGet("{id:long}")]
    public async Task<ActionResult<ApiResponse<CategoryResponse>>> GetById(long id)
    {
        var result = await categoryService.GetByIdAsync(id);

        return Ok(ApiResponse<CategoryResponse>.Ok(result, "Category retrieved successfully"));
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ApiResponse<CategoryResponse>>> Create([FromBody] CategoryRequest request)
    {
        var result = await categoryService.CreateAsync(request);

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Id },
            ApiResponse<CategoryResponse>.Ok(result, "Category created successfully"));
    }

    [HttpPut("{id:long}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ApiResponse<CategoryResponse>>> Update(long id, [FromBody] CategoryRequest request)
    {
        var result = await categoryService.UpdateAsync(id, request);

        return Ok(ApiResponse<CategoryResponse>.Ok(result, "Category updated successfully"));
    }

    [HttpDelete("{id:long}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ApiResponse<object?>>> Delete(long id)
    {
        await categoryService.DeleteAsync(id);

        return Ok(ApiResponse<object?>.Ok(null, "Category deleted successfully"));
    }
}

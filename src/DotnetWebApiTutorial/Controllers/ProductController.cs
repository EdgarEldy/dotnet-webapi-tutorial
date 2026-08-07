using DotnetWebApiTutorial.Dtos.Common;
using DotnetWebApiTutorial.Dtos.Product;
using DotnetWebApiTutorial.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DotnetWebApiTutorial.Controllers;

[ApiController]
[Route("api/v1/products")]
public class ProductController(IProductService productService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PageResponse<ProductResponse>>>> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] long? categoryId = null)
    {
        var result = await productService.GetAllAsync(page, pageSize, categoryId);

        return Ok(ApiResponse<PageResponse<ProductResponse>>.Ok(result, "Products retrieved successfully"));
    }

    [HttpGet("{id:long}")]
    public async Task<ActionResult<ApiResponse<ProductResponse>>> GetById(long id)
    {
        var result = await productService.GetByIdAsync(id);

        return Ok(ApiResponse<ProductResponse>.Ok(result, "Product retrieved successfully"));
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ApiResponse<ProductResponse>>> Create([FromBody] ProductRequest request)
    {
        var result = await productService.CreateAsync(request);

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Id },
            ApiResponse<ProductResponse>.Ok(result, "Product created successfully"));
    }

    [HttpPut("{id:long}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ApiResponse<ProductResponse>>> Update(long id, [FromBody] ProductRequest request)
    {
        var result = await productService.UpdateAsync(id, request);

        return Ok(ApiResponse<ProductResponse>.Ok(result, "Product updated successfully"));
    }

    [HttpDelete("{id:long}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ApiResponse<object?>>> Delete(long id)
    {
        await productService.DeleteAsync(id);

        return Ok(ApiResponse<object?>.Ok(null, "Product deleted successfully"));
    }
}

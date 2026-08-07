using DotnetWebApiTutorial.Dtos.Common;
using DotnetWebApiTutorial.Dtos.Order;
using DotnetWebApiTutorial.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace DotnetWebApiTutorial.Controllers;

[ApiController]
[Route("api/v1/orders")]
public class OrderController(IOrderService orderService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PageResponse<OrderResponse>>>> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] long? customerId = null,
        [FromQuery] long? productId = null)
    {
        var result = await orderService.GetAllAsync(page, pageSize, customerId, productId);

        return Ok(ApiResponse<PageResponse<OrderResponse>>.Ok(result, "Orders retrieved successfully"));
    }

    [HttpGet("{id:long}")]
    public async Task<ActionResult<ApiResponse<OrderResponse>>> GetById(long id)
    {
        var result = await orderService.GetByIdAsync(id);

        return Ok(ApiResponse<OrderResponse>.Ok(result, "Order retrieved successfully"));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<OrderResponse>>> Create([FromBody] OrderRequest request)
    {
        var result = await orderService.CreateAsync(request);

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Id },
            ApiResponse<OrderResponse>.Ok(result, "Order created successfully"));
    }

    [HttpPut("{id:long}")]
    public async Task<ActionResult<ApiResponse<OrderResponse>>> Update(long id, [FromBody] OrderRequest request)
    {
        var result = await orderService.UpdateAsync(id, request);

        return Ok(ApiResponse<OrderResponse>.Ok(result, "Order updated successfully"));
    }

    [HttpDelete("{id:long}")]
    public async Task<ActionResult<ApiResponse<object?>>> Delete(long id)
    {
        await orderService.DeleteAsync(id);

        return Ok(ApiResponse<object?>.Ok(null, "Order deleted successfully"));
    }
}

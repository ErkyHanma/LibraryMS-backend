using Asp.Versioning;
using LibraryMS.Core.Application.Dtos.Book;
using LibraryMS.Core.Application.Dtos.Category;
using LibraryMS.Core.Application.Interfaces;
using LibraryMS.Core.Domain.Common.Enum;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibraryMS.WebApi.Controllers.v1
{
    [ApiVersion("1.0")]
    public class CategoriesController : BaseController
    {
        private readonly ICategoryService _categoryService;

        public CategoriesController(ICategoryService categoryService)
        {
            _categoryService = categoryService;
        }

        // GET
        [HttpGet]
        [Authorize(Roles = $"{nameof(Roles.Admin)}, {nameof(Roles.Librarian)}, {nameof(Roles.User)}, {nameof(Roles.Demo)}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(BookDto))]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetAllCategories()
        {
            var categories = await _categoryService.GetAllAsync();
            return Ok(categories);
        }

        // GET
        [HttpGet("pagination")]
        [Authorize(Roles = $"{nameof(Roles.Admin)}, {nameof(Roles.Librarian)}, {nameof(Roles.User)}, {nameof(Roles.Demo)}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(BookDto))]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetAllCategoriesWithPagination(
            [FromQuery] string? search,
            [FromQuery] string? order,
            [FromQuery] int page,
            [FromQuery] int limit
            )
        {
            var categories = await _categoryService.GetAllWithPaginationAsync(search, order, page, limit);
            return Ok(categories);
        }


        // GET
        [HttpGet("popular")]
        [Authorize(Roles = $"{nameof(Roles.Admin)}, {nameof(Roles.Librarian)}, {nameof(Roles.User)}, {nameof(Roles.Demo)}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(BookDto))]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetPopularCategories([FromQuery] int limit = 10)
        {
            var categories = await _categoryService.GetPopularCategoriesAsync(limit);
            return Ok(categories);
        }

        // GET
        [HttpGet("{id}")]
        [Authorize(Roles = $"{nameof(Roles.Admin)}, {nameof(Roles.Librarian)}, {nameof(Roles.User)}, {nameof(Roles.Demo)}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(CategoryDto))]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetCategoryById(int id)
        {
            var category = await _categoryService.GetByIdAsync(id);

            if (category == null)
            {
                return NotFound($"Category with ID {id} not found");
            }

            return Ok(category);

        }


        // POST
        [HttpPost]
        [Authorize(Roles = $"{nameof(Roles.Admin)}")]
        [ProducesResponseType(StatusCodes.Status201Created, Type = typeof(CategoryDto))]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> AddCategory([FromBody] AddCategoryDto dto)
        {
            var addedCategory = await _categoryService.AddAsync(dto);


            if (addedCategory == null)
                return BadRequest("Failed to add category.");

            return StatusCode(StatusCodes.Status201Created, addedCategory);

        }


        // PUT
        [HttpPut("{id}")]
        [Authorize(Roles = $"{nameof(Roles.Admin)}")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(CategoryDto))]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> EditCategory(int id, [FromBody] EditCategoryDto dto)
        {
            var editedCategory = await _categoryService.EditAsync(id, dto);

            if (editedCategory == null)
                return BadRequest("Failed to edit category.");

            return Ok(editedCategory);

        }

        // DELETE
        [HttpDelete("{id}")]
        [Authorize(Roles = $"{nameof(Roles.Admin)}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> Delete(int id)
        {
            var isDeleted = await _categoryService.DeleteAsync(id);

            if (!isDeleted)
                return BadRequest("Failed to delete category.");

            return NoContent();

        }

    }
}

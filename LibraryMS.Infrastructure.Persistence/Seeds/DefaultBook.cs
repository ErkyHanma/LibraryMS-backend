using LibraryMS.Core.Application.Interfaces;
using LibraryMS.Core.Domain.Entities;
using LibraryMS.Infrastructure.Persistence.Contexts;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

public static class DefaultBook
{
    private const string CoverFolder = "LibraryMS/books/covers";
    private const int DefaultTotalCopies = 5;

    private sealed record SeedBook(
        string Title,
        string Author,
        string Description,
        string Summary,
        int Pages,
        DateTime PublishDate,
        string CoverFileName,
        string[] Categories);

    private static readonly SeedBook[] Books =
    [
        new(
            Title: "Clean Code",
            Author: "Robert C. Martin",
            Description: "A handbook of agile software craftsmanship that teaches how to write, read, and refactor code so it stays understandable and maintainable.",
            Summary: "Robert C. Martin distills decades of experience into practical rules for naming, functions, comments, formatting, error handling, and testing. Through case studies and refactoring examples, the book shows how small, disciplined choices keep a codebase clean as it grows.",
            Pages: 464,
            PublishDate: new DateTime(2008, 8, 1, 0, 0, 0, DateTimeKind.Utc),
            CoverFileName: "clean-code.jpg",
            Categories: ["Programming"]),
        new(
            Title: "The Pragmatic Programmer",
            Author: "Andrew Hunt, David Thomas",
            Description: "A guide to practical software craftsmanship covering topics from personal responsibility and career development to architectural techniques and testing.",
            Summary: "Andrew Hunt and David Thomas present timeless advice for developers who want to build reliable software and adapt to changing requirements. The twentieth-anniversary edition revisits classic topics such as DRY, tracer bullets, and decoupling, alongside new material on concurrency, teams, and practical tooling.",
            Pages: 352,
            PublishDate: new DateTime(2019, 9, 13, 0, 0, 0, DateTimeKind.Utc),
            CoverFileName: "the-pragmatic-programmer.jpg",
            Categories: ["Programming"]),
        new(
            Title: "Pedagogy of the Oppressed",
            Author: "Paulo Freire",
            Description: "A foundational work in critical pedagogy that challenges traditional education and proposes a dialogical model of learning and liberation.",
            Summary: "Paulo Freire critiques the banking model of education, in which teachers deposit knowledge into passive students, and argues for education as a practice of freedom. The book remains a central reference for educators, students, and community organizers interested in critical consciousness and social change.",
            Pages: 183,
            PublishDate: new DateTime(2000, 9, 1, 0, 0, 0, DateTimeKind.Utc),
            CoverFileName: "pedagogy-of-the-oppressed.jpg",
            Categories: ["Education"]),
        new(
            Title: "Sapiens: A Brief History of Humankind",
            Author: "Yuval Noah Harari",
            Description: "An overview of human history that explores how Homo sapiens came to dominate the planet through cognitive, agricultural, and scientific revolutions.",
            Summary: "Yuval Noah Harari traces the story of humankind from the emergence of foraging societies to the modern world. The book examines how shared myths, language, money, religion, and empires shaped human cooperation, and asks what the future may hold for our species.",
            Pages: 464,
            PublishDate: new DateTime(2015, 2, 10, 0, 0, 0, DateTimeKind.Utc),
            CoverFileName: "sapiens.jpg",
            Categories: ["History"]),
        new(
            Title: "Guns, Germs, and Steel: The Fates of Human Societies",
            Author: "Jared Diamond",
            Description: "A wide-ranging account of why different human societies developed at different rates, drawing on geography, biology, and history.",
            Summary: "Jared Diamond argues that environmental differences, including access to domesticable plants and animals, continental geography, and the spread of disease, shaped the trajectories of human societies over the past thirteen thousand years. The book offers a broad framework for understanding global history and inequality.",
            Pages: 528,
            PublishDate: new DateTime(2017, 3, 7, 0, 0, 0, DateTimeKind.Utc),
            CoverFileName: "guns-germs-and-steel.jpg",
            Categories: ["History"])
    ];

    public static async Task SeedAsync(
        LibraryMSContext context,
        ICloudinaryService cloudinaryService,
        ILogger logger)
    {
        var coverDirectory = Path.Combine(AppContext.BaseDirectory, "Seeds", "Assets", "BookCovers");
        var categories = await context.Categories.ToListAsync();
        var categoriesByName = categories.ToDictionary(category => category.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var book in Books)
        {
            var exists = await context.Books
                .IgnoreQueryFilters()
                .AnyAsync(existing => existing.Title == book.Title && existing.Author == book.Author);

            if (exists)
                continue;

            var missingCategories = book.Categories
                .Where(name => !categoriesByName.ContainsKey(name))
                .ToList();

            if (missingCategories.Count > 0)
            {
                logger.LogWarning(
                    "Skipping seed book '{Title}' because categories are missing: {Categories}",
                    book.Title,
                    string.Join(", ", missingCategories));
                continue;
            }

            var coverPath = Path.Combine(coverDirectory, book.CoverFileName);
            if (!File.Exists(coverPath))
            {
                logger.LogWarning(
                    "Skipping seed book '{Title}' because cover file '{CoverPath}' was not found",
                    book.Title,
                    coverPath);
                continue;
            }

            await SeedBookWithCoverAsync(context, cloudinaryService, logger, book, coverPath, categoriesByName);
        }
    }

    private static async Task SeedBookWithCoverAsync(
        LibraryMSContext context,
        ICloudinaryService cloudinaryService,
        ILogger logger,
        SeedBook book,
        string coverPath,
        Dictionary<string, Category> categoriesByName)
    {
        Book? entity = null;
        string? uploadedImageKey = null;

        try
        {
            await using var stream = File.OpenRead(coverPath);
            var formFile = new FormFile(stream, 0, stream.Length, "cover", book.CoverFileName)
            {
                Headers = new HeaderDictionary(),
                ContentType = "image/jpeg"
            };

            var uploadedImage = await cloudinaryService.UploadImageAsync(formFile, CoverFolder);
            uploadedImageKey = uploadedImage.FileImageKey;

            entity = new Book
            {
                Title = book.Title,
                Author = book.Author,
                Description = book.Description,
                Summary = book.Summary,
                Pages = book.Pages,
                PublishDate = book.PublishDate,
                CoverImageUrl = uploadedImage.FileImageUrl,
                CoverImageKey = uploadedImage.FileImageKey,
                TotalCopies = DefaultTotalCopies,
                AvailableCopies = DefaultTotalCopies,
                CreatedAt = DateTime.UtcNow,
                BookCategories = book.Categories
                    .Select(name => new BookCategory { CategoryId = categoriesByName[name].CategoryId })
                    .ToList()
            };

            context.Books.Add(entity);
            await context.SaveChangesAsync();
            uploadedImageKey = null;
        }
        catch (Exception exception)
        {
            if (entity != null)
            {
                foreach (var bookCategory in entity.BookCategories.ToList())
                    context.Entry(bookCategory).State = EntityState.Detached;

                context.Entry(entity).State = EntityState.Detached;
            }

            if (uploadedImageKey != null)
            {
                try
                {
                    await cloudinaryService.DeleteImageAsync(uploadedImageKey);
                }
                catch (Exception cleanupException)
                {
                    logger.LogWarning(
                        cleanupException,
                        "Failed to delete uploaded cover '{CoverImageKey}' for seed book '{Title}'",
                        uploadedImageKey,
                        book.Title);
                }
            }

            logger.LogError(exception, "Failed to seed book '{Title}'", book.Title);
        }
    }
}

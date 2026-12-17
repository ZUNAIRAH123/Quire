using Quire.Web.Models;
using Quire.Web.Services;

namespace Quire.Web.Data;

/// <summary>Demo products for a new, empty database. The illustrations are in wwwroot/images/products.</summary>
public static class SampleCatalog
{
    private record Item(
        string Name, string Sku, decimal Price, int Stock, int LowStock, bool Featured, string Image, string Description);

    public static void AddTo(ApplicationDbContext db, DateTime now)
    {
        AddCategory(db, now, "Notebooks and Journals",
            "Hardcovers, pocket books and planners with paper that takes ink well.",
        [
            new("Margin Hardcover Notebook", "QR-NB-101", 14.90m, 60, 10, true, "margin-hardcover-notebook",
                "A5 hardcover with 192 ruled pages of 100 gsm paper. The red margin line leaves room for dates and corrections, and the binding opens flat on a desk."),
            new("Pocket Notebooks, Set of 3", "QR-NB-102", 9.50m, 85, 15, false, "pocket-notebooks",
                "Three stitched notebooks, 9 by 14 cm, with 48 dotted pages each. Small enough for a coat pocket and light enough to forget about."),
            new("Undated Weekly Planner", "QR-NB-103", 22.00m, 34, 8, true, "weekly-planner",
                "A week on two pages, with no printed dates, so you can start in any month and skip a holiday without wasting paper. Includes a ribbon marker."),
            new("Spiral Sketch Journal", "QR-NB-104", 17.25m, 28, 6, false, "spiral-sketch-journal",
                "80 sheets of 160 gsm cartridge paper with a light tooth. The steel spiral lets the cover fold fully back while you draw.")
        ]);

        AddCategory(db, now, "Pens and Ink",
            "Fountain pens, rollerballs, gel pens and bottled ink.",
        [
            new("Harbour Fountain Pen", "QR-PN-201", 38.00m, 18, 5, true, "harbour-fountain-pen",
                "A medium steel nib in a lacquered navy barrel. Ships with a converter for bottled ink and one blue cartridge."),
            new("Gel Pens, Set of 6", "QR-PN-202", 11.40m, 120, 20, false, "gel-pens",
                "Six quick-drying 0.5 mm gel pens in blue, red, green, violet, orange and navy. Refills are available for every colour."),
            new("Midnight Bottled Ink, 50 ml", "QR-PN-203", 15.75m, 26, 6, true, "bottled-ink",
                "A deep blue dye ink that flows well and cleans out with plain water. The wide glass bottle fits the largest nibs."),
            new("Brass Rollerball", "QR-PN-204", 29.00m, 14, 4, false, "brass-rollerball",
                "Turned from solid brass with a threaded cap. The metal is uncoated, so it darkens with use and polishes back to bright.")
        ]);

        AddCategory(db, now, "Art Supplies",
            "Paint, pencils and brushes for sketchbooks and studios.",
        [
            new("Watercolour Pan Set, 12 Colours", "QR-AR-301", 34.50m, 22, 5, true, "watercolour-pan-set",
                "Twelve half pans in a metal tin with a fold-out mixing palette. Each pan can be replaced on its own."),
            new("Colour Pencils, Tin of 12", "QR-AR-302", 27.00m, 31, 6, false, "colour-pencils-tin",
                "Wax-based pencils with a soft 3.8 mm core for smooth layering. The tin keeps the points safe in a bag."),
            new("Round Brush Set, 5 Sizes", "QR-AR-303", 18.60m, 24, 5, false, "round-brush-set",
                "Five synthetic round brushes, sizes 2 to 12, that hold a fine point and spring back when wet."),
            new("Graphite Pencils, 2H to 4B", "QR-AR-304", 10.90m, 72, 12, true, "graphite-pencils",
                "Six drawing pencils from a crisp 2H to a dark 4B. Cedar casing sharpens cleanly without splitting.")
        ]);

        AddCategory(db, now, "Desk and Organisation",
            "Trays, pots and small tools that keep a desk usable.",
        [
            new("Oak Desk Tray, Three Tier", "QR-DK-401", 46.00m, 9, 4, false, "oak-desk-tray",
                "Three A4 shelves in oiled oak. Arrives flat with four bolts and the key to tighten them."),
            new("Ceramic Pencil Cup", "QR-DK-402", 16.50m, 27, 6, false, "ceramic-pencil-cup",
                "A heavy glazed cup with a blue band. It holds about twenty pens and does not tip when the long ones lean."),
            new("Steel Scissors, 20 cm", "QR-DK-403", 13.20m, 0, 5, false, "steel-scissors",
                "Stainless blades with soft-grip handles for the right or left hand. Cuts paper, card and light fabric."),
            new("Washi Tape, Set of 4", "QR-DK-404", 8.75m, 64, 12, true, "washi-tape-set",
                "Four rolls of patterned paper tape, each 15 mm by 10 m. Lifts off most paper without tearing it.")
        ]);

        AddCategory(db, now, "Paper and Cards",
            "Writing paper, envelopes, cards and sticky notes.",
        [
            new("Cotton Writing Paper, 50 Sheets", "QR-PA-501", 19.80m, 30, 6, false, "cotton-writing-paper",
                "A4 sheets in 120 gsm cotton paper with faint ruled lines. Made for letters that people keep."),
            new("Envelopes, Pack of 25", "QR-PA-502", 7.90m, 90, 15, false, "envelopes",
                "C6 envelopes in white, sky and yellow with gummed flaps. They fit a folded A4 sheet or an A6 card."),
            new("Folded Note Cards, Set of 8", "QR-PA-503", 12.50m, 41, 8, true, "folded-cards",
                "Two designs, four of each, blank inside on 300 gsm card. Envelopes included."),
            new("Sticky Notes, 4 Pads", "QR-PA-504", 4.25m, 4, 10, false, "sticky-notes",
                "Four pads of 100 notes, 76 mm square. The adhesive holds to a monitor and peels off clean.")
        ]);
    }

    private static void AddCategory(ApplicationDbContext db, DateTime now, string name, string description, Item[] items)
    {
        var category = new Category { Name = name, Slug = SlugGenerator.Create(name), Description = description };
        foreach (var item in items)
        {
            var product = new Product
            {
                Name = item.Name,
                Slug = SlugGenerator.Create(item.Name),
                Sku = item.Sku,
                Description = item.Description,
                Price = item.Price,
                StockQuantity = item.Stock,
                LowStockThreshold = item.LowStock,
                IsFeatured = item.Featured,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            product.Images.Add(new ProductImage { Url = $"/images/products/{item.Image}.svg" });

            if (item.Stock > 0)
            {
                product.StockMovements.Add(new StockMovement
                {
                    QuantityChange = item.Stock,
                    Reason = StockMovementReason.InitialStock,
                    CreatedAtUtc = now
                });
            }

            category.Products.Add(product);
        }

        db.Categories.Add(category);
    }
}

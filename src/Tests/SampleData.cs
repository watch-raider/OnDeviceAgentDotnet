namespace LocalAI.Tests;

/// <summary>
/// One driver's day, shaped like the real API (the models in DriverAgent.Core/Model).
/// Factories return fresh objects so a test can mutate its copy (for example a collection state) without leaking.
/// </summary>
internal static class SampleData
{
    /// <summary>Collections 1004 and 1005 are already collected, 1006 is accepted, the rest are unaccepted.</summary>
    public static List<Collection> Collections() =>
    [
        new() { CollectionID = 1001, CompanyName = "Harbour Print Co", Addr1 = "Unit 4 Harbour Estate", Town = "Leeds", County = "West Yorkshire", PostCode = "LS9 8AB", TimeReady = "09:00", CloseAt = "12:00", BookedBy = "Sarah Lowe", Telephone = "0113 496 0101", SpclInstructions = "Ring bell at loading dock", State = 0, TotalPieces = 3, TotalWeight = 14.5 },
        new() { CollectionID = 1002, CompanyName = "Birch & Co Solicitors", Addr1 = "7 Birch Lane", Town = "York", County = "North Yorkshire", PostCode = "YO1 7HH", TimeReady = "10:30", CloseAt = "15:00", BookedBy = "Tom Reid", Telephone = "01904 555 018", SpclInstructions = "Reception on 2nd floor", State = 0, TotalPieces = 2, TotalWeight = 6.7 },
        new() { CollectionID = 1003, CompanyName = "Hull Marine Supplies", Addr1 = "90 Mill Street", Town = "Hull", County = "East Yorkshire", PostCode = "HU2 8PQ", TimeReady = "13:00", CloseAt = "17:00", BookedBy = "Dev Shah", Telephone = "01482 330 712", SpclInstructions = "Heavy items, use tail lift", State = 0, TotalPieces = 6, TotalWeight = 31.0 },
        new() { CollectionID = 1004, CompanyName = "Northgate Pharmacy", Addr1 = "22 Northgate", Town = "Wakefield", County = "West Yorkshire", PostCode = "WF1 1JA", TimeReady = "08:30", CloseAt = "10:00", BookedBy = "Anna Clark", Telephone = "01924 290 144", State = 3, TotalPieces = 2, TotalWeight = 4.0 },
        new() { CollectionID = 1005, CompanyName = "Calder Engineering", Addr1 = "Unit 9 Calder Park", Town = "Huddersfield", County = "West Yorkshire", PostCode = "HD1 3DF", TimeReady = "11:00", CloseAt = "14:00", BookedBy = "Mark Ellis", Telephone = "01484 612 300", State = 3, TotalPieces = 4, TotalWeight = 22.0 },
        new() { CollectionID = 1006, CompanyName = "Rowntree Bakery Outlet", Addr1 = "5 Market Place", Town = "Malton", County = "North Yorkshire", PostCode = "YO17 7LX", TimeReady = "14:00", CloseAt = "16:00", BookedBy = "Lee Owen", Telephone = "01653 600 245", State = 2, TotalPieces = 2, TotalWeight = 3.5 },
        new() { CollectionID = 1007, CompanyName = "Eastgate Textiles", Addr1 = "38 Eastgate", Town = "Beverley", County = "East Yorkshire", PostCode = "HU17 0DT", TimeReady = "15:30", CloseAt = "18:00", BookedBy = "Priya Nair", Telephone = "01482 870 533", SpclInstructions = "Goods in through back gate", State = 0, TotalPieces = 5, TotalWeight = 18.0 },
    ];

    /// <summary>Drops for the day. Job numbers are how a driver refers to a delivery.</summary>
    public static List<Delivery> Deliveries() =>
    [
        new() { ConsignmentID = 5001, JobNo = "JN-58101", AttnOf = "Ahmed Patel", CompanyName = "Patel Dental Practice", Addr1 = "3 Kings Road", Town = "Leeds", PostCode = "LS1 4DL", Telephone = "0113 255 0199", SpclInstructions = "Use side entrance", Pieces = 2, Weight = 5.0 },
        new() { ConsignmentID = 5002, JobNo = "JN-58102", AttnOf = "Mike Jones", CompanyName = "Jones & Sons Builders", Addr1 = "18 Oak Avenue", Town = "Bradford", PostCode = "BD3 9QA", Pieces = 1, Weight = 1.1 },
        new() { ConsignmentID = 5003, JobNo = "JN-58103", AttnOf = "Grace Okafor", CompanyName = "Okafor Opticians", Addr1 = "44 River Walk", Town = "York", PostCode = "YO24 1AB", Pieces = 4, Weight = 9.8 },
        new() { ConsignmentID = 5004, JobNo = "JN-58104", CompanyName = "Greenfield Florist", Addr1 = "9 Spring Gardens", Town = "Hull", PostCode = "HU3 1LH", Pieces = 1, Weight = 0.8 },
        new() { ConsignmentID = 5005, JobNo = "JN-58105", CompanyName = "Thornton Veterinary", Addr1 = "120 Otley Road", Town = "Leeds", PostCode = "LS6 3PU", SpclInstructions = "Fragile, keep upright", Pieces = 3, Weight = 12.4 },
        new() { ConsignmentID = 5006, JobNo = "JN-58106", CompanyName = "Brindle Hardware", Addr1 = "5 Westgate", Town = "Wakefield", PostCode = "WF1 2TE", Pieces = 2, Weight = 7.3 },
        new() { ConsignmentID = 5007, JobNo = "JN-58107", CompanyName = "Castle Café", Addr1 = "2 Castle Hill", Town = "York", PostCode = "YO1 9RN", Pieces = 1, Weight = 1.9 },
    ];

    /// <summary>Items that belong to a collection. A collection can have none.</summary>
    public static List<Consignment> Consignments() =>
    [
        new() { ConsignmentID = 7001, JobNo = "CN-2201", CompanyName = "Lakeside Kitchens", Addr1 = "14 Lakeside Way", Town = "Leeds", Country = "United Kingdom", Contents = "Kitchen tap parts", Pieces = 1, Weight = 6.0, CollectionID = 1001, AgentAWB = "AWB7001", PcsWeight = "1 x 6.0kg" },
        new() { ConsignmentID = 7002, JobNo = "CN-2202", CompanyName = "Ferris Plumbing", Addr1 = "2 Ferris Court", Town = "Leeds", Country = "United Kingdom", Contents = "Pipe fittings", Pieces = 1, Weight = 4.5, CollectionID = 1001, AgentAWB = "AWB7002", PcsWeight = "1 x 4.5kg" },
        new() { ConsignmentID = 7003, JobNo = "CN-2203", CompanyName = "Dunn Stationery", Addr1 = "77 Dunn Street", Town = "Bradford", Country = "United Kingdom", Contents = "Printer toner", Pieces = 1, Weight = 4.0, CollectionID = 1001, AgentAWB = "AWB7003", PcsWeight = "1 x 4.0kg" },
        new() { ConsignmentID = 7004, JobNo = "CN-2204", CompanyName = "Oakley Furniture", Addr1 = "31 Oakley Road", Town = "Harrogate", Country = "United Kingdom", Contents = "Desk lamp", Pieces = 1, Weight = 2.2, CollectionID = 1002, AgentAWB = "AWB7004", PcsWeight = "1 x 2.2kg" },
        new() { ConsignmentID = 7005, JobNo = "CN-2205", CompanyName = "Crown Electrical", Addr1 = "8 Crown Parade", Town = "Selby", Country = "United Kingdom", Contents = "Cable reels", Pieces = 1, Weight = 4.5, CollectionID = 1002, AgentAWB = "AWB7005", PcsWeight = "1 x 4.5kg", IsChecked = true },
        new() { ConsignmentID = 7006, JobNo = "CN-2206", CompanyName = "Ridley Bookbinders", Addr1 = "60 Ridley Street", Town = "Hull", Country = "United Kingdom", SpclInstructions = "Signature required", Contents = "Printed stock", Pieces = 6, Weight = 31.0, CollectionID = 1003, AgentAWB = "AWB7006", PcsWeight = "6 x 5.2kg" },
        new() { ConsignmentID = 7007, JobNo = "CN-2207", CompanyName = "Summit Gym", Addr1 = "11 Summit Park", Town = "Wakefield", Country = "United Kingdom", Contents = "Dumbbell set", Pieces = 1, Weight = 1.5, CollectionID = 1004, AgentAWB = "AWB7007", PcsWeight = "1 x 1.5kg" },
        new() { ConsignmentID = 7008, JobNo = "CN-2208", CompanyName = "Pennine Pet Supplies", Addr1 = "3 Pennine Road", Town = "Huddersfield", Country = "United Kingdom", Contents = "Pet food", Pieces = 1, Weight = 2.5, CollectionID = 1004, AgentAWB = "AWB7008", PcsWeight = "1 x 2.5kg", IsChecked = true },
    ];

    /// <summary>Response of GET Driver/Summary. Keys carried over from the earlier fake, not yet checked against the live API.</summary>
    public const string SummaryJson =
        """{"totalDeliveries":7,"completedDeliveries":3,"totalCollections":7,"completedCollections":2,"sameDayJobs":2,"completedSameDayJobs":1}""";
}

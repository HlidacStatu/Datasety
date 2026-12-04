namespace HlidacStatu.CrvzImport.Tests;

public sealed class AnnualReportCsvParserTests
{
    [Fact]
    public void Parse_RealExportSample_ReadsAllColumns()
    {
        using var csv = TestData.Open(TestData.SampleCsv);

        var reports = AnnualReportCsvParser.Parse(csv);

        Assert.Equal(4, reports.Count);
        var first = reports[0];
        Assert.Equal("106128", first.Id);
        Assert.Equal(106128, first.RecordId);
        Assert.Equal(1627256314, first.DataMessageId);
        Assert.Equal("Mateřská škola Ostrava, Lechowiczova 8, příspěvková organizace", first.ObligedBody);
        Assert.Equal("66739721", first.Ico);
        Assert.Equal("59jkwep", first.DataBoxId);
        Assert.Equal(2025, first.Year);
        Assert.Equal(new DateTime(2026, 1, 1), first.Published);
        Assert.Equal("http://portal.gov.cz/moduly/crvz-106/59jkwep-materska-skola-ostrava-lechowiczova-8-prispevkova-organizace/2025", first.Url);
        Assert.Equal(1, first.Version);
        Assert.Equal(new DateTime(2026, 1, 1), first.LastChange);
        Assert.Equal("false", first.ContainsJudgmentCopy);
    }

    [Fact]
    public void Parse_EmptyIco_IsNull()
    {
        using var csv = TestData.Open(TestData.SampleCsv);

        var report = AnnualReportCsvParser.Parse(csv).Single(r => r.RecordId == 106934);

        Assert.Null(report.Ico);
    }

    [Fact]
    public void Parse_IcoWithLeadingZeros_KeepsThem()
    {
        using var csv = TestData.Open(TestData.SampleCsv);

        var report = AnnualReportCsvParser.Parse(csv).Single(r => r.RecordId == 106343);

        Assert.Equal("00259705", report.Ico);
        Assert.Equal(3, report.Version);
        Assert.Equal(new DateTime(2026, 1, 15), report.LastChange);
    }

    [Fact]
    public void Parse_CountsAndFlags_AreRead()
    {
        using var csv = TestData.Open(TestData.SampleCsv);

        var report = AnnualReportCsvParser.Parse(csv).Single(r => r.RecordId == 101386);

        Assert.Equal(145, report.RequestsFiled);
        Assert.Equal(28, report.RequestsRefused);
        Assert.Equal(3, report.AppealsFiled);
        Assert.Equal(2, report.ComplaintsFiled);
        Assert.Equal(0, report.ExclusiveLicencesGranted);
        Assert.Equal("true", report.ContainsJudgmentCopy);
        Assert.Equal("true", report.ContainsOtherInformation);
    }

    [Fact]
    public void Parse_TextWithSurroundingSpaces_IsTrimmed()
    {
        using var csv = TestData.Csv(TestData.Header + "\n1,2,\"Úřad \",00000001,abc1234,2025,2026-01-01,http://x,1,2026-01-01,0,0,0,0,0,False,TRUE\n");

        var report = AnnualReportCsvParser.Parse(csv).Single();

        Assert.Equal("Úřad", report.ObligedBody);
        Assert.Equal("false", report.ContainsJudgmentCopy);
        Assert.Equal("true", report.ContainsOtherInformation);
    }

    [Fact]
    public void Parse_UnexpectedHeader_Throws()
    {
        using var csv = TestData.Csv(TestData.Header.Replace("IČO", "ICO", StringComparison.Ordinal) + "\n");

        Assert.Throws<InvalidDataException>(() => AnnualReportCsvParser.Parse(csv));
    }

    [Fact]
    public void Parse_EmptyFile_Throws()
    {
        using var csv = TestData.Csv(string.Empty);

        Assert.Throws<InvalidDataException>(() => AnnualReportCsvParser.Parse(csv));
    }

    [Theory]
    [InlineData("x,2,Úřad,00000001,abc1234,2025,2026-01-01,http://x,1,2026-01-01,0,0,0,0,0,false,false", "ID záznamu")]
    [InlineData("1,2,Úřad,123,abc1234,2025,2026-01-01,http://x,1,2026-01-01,0,0,0,0,0,false,false", "IČO")]
    [InlineData("1,2,Úřad,00000001,abc1234,2025,1.1.2026,http://x,1,2026-01-01,0,0,0,0,0,false,false", "Zveřejněno")]
    [InlineData("1,2,Úřad,00000001,abc1234,2025,2026-01-01,http://x,1,2026-01-01,-1,0,0,0,0,false,false", "Počet podaných žádostí o informace")]
    [InlineData("1,2,Úřad,00000001,abc1234,2025,2026-01-01,http://x,1,2026-01-01,0,0,0,0,0,ano,false", "Obsahuje opis rozsudku")]
    [InlineData("1,2,,00000001,abc1234,2025,2026-01-01,http://x,1,2026-01-01,0,0,0,0,0,false,false", "Povinný subjekt")]
    public void Parse_InvalidValue_ThrowsNamingTheColumn(string row, string column)
    {
        using var csv = TestData.Csv(TestData.Header + "\n" + row + "\n");

        var error = Assert.Throws<InvalidDataException>(() => AnnualReportCsvParser.Parse(csv));

        Assert.Contains(column, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_DuplicateRecordId_Throws()
    {
        const string row = "1,2,Úřad,00000001,abc1234,2025,2026-01-01,http://x,1,2026-01-01,0,0,0,0,0,false,false";
        using var csv = TestData.Csv(TestData.Header + "\n" + row + "\n" + row + "\n");

        Assert.Throws<InvalidDataException>(() => AnnualReportCsvParser.Parse(csv));
    }
}

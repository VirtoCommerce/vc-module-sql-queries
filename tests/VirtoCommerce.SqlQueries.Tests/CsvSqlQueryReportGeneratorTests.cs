using System;
using System.Data;
using System.Text;
using VirtoCommerce.SqlQueries.Core.Models;
using VirtoCommerce.SqlQueries.Data.Services;
using Xunit;

namespace VirtoCommerce.SqlQueries.Tests;

[Trait("Category", "Unit")]
public class CsvSqlQueryReportGeneratorTests
{
    [Fact]
    public void GenerateReport_ReturnsCsvContentType()
    {
        // Arrange
        var generator = new CsvSqlQueryReportGenerator();

        // Act
        var report = generator.GenerateReport(new DataTable(), new SqlQueryReportContext());

        // Assert
        Assert.Equal("text/csv", generator.ContentType);
        Assert.Equal(generator.ContentType, report.ContentType);
    }

    [Fact]
    public void GenerateReport_SafeValues_QuotesEveryField()
    {
        // Arrange
        var table = BuildTable(["Name", "Qty"], ["Widget", 5]);

        // Act
        var lines = GenerateLines(table);

        // Assert
        Assert.Equal("\"Name\",\"Qty\"", lines[0]);
        Assert.Equal("\"Widget\",\"5\"", lines[1]);
    }

    [Theory]
    [InlineData("=1+1")]
    [InlineData("+2+3")]
    [InlineData("-100")]
    [InlineData("@SUM(A1:A5)")]
    [InlineData("\tTAB")]
    [InlineData("\rCR")]
    public void GenerateReport_ValueStartsWithFormulaCharacter_PrefixesWithSingleQuote(string input)
    {
        // Arrange
        var table = BuildTable(["Payload"], [input]);

        // Act
        var lines = GenerateLines(table);

        // Assert
        Assert.Equal($"\"'{input}\"", lines[1]);
    }

    [Theory]
    [InlineData("=cmd|'calc'")]
    [InlineData("+LOOKUP")]
    public void GenerateReport_HeaderStartsWithFormulaCharacter_PrefixesWithSingleQuote(string header)
    {
        // Arrange
        var table = BuildTable([header], ["x"]);

        // Act
        var lines = GenerateLines(table);

        // Assert
        Assert.Equal($"\"'{header}\"", lines[0]);
    }

    [Fact]
    public void GenerateReport_NumericColumnWithFormulaHeader_NeutralisesHeaderAndKeepsValue()
    {
        // Arrange
        var table = new DataTable();
        table.Columns.Add("=SUM(A1)", typeof(int));
        table.Rows.Add(-100);

        // Act
        var lines = GenerateLines(table);

        // Assert
        Assert.Equal("\"'=SUM(A1)\"", lines[0]);
        Assert.Equal("\"-100\"", lines[1]);
    }

    [Fact]
    public void GenerateReport_ValueContainsDoubleQuote_DoublesIt()
    {
        // Arrange
        var table = BuildTable(["Note"], ["He said \"hi\""]);

        // Act
        var lines = GenerateLines(table);

        // Assert
        Assert.Equal("\"He said \"\"hi\"\"\"", lines[1]);
    }

    [Fact]
    public void GenerateReport_FieldContainsComma_IsEnclosedInQuotes()
    {
        // Arrange
        var table = BuildTable(["Col, A"], ["Baker St, 221B"]);

        // Act
        var lines = GenerateLines(table);

        // Assert
        Assert.Equal("\"Col, A\"", lines[0]);
        Assert.Equal("\"Baker St, 221B\"", lines[1]);
    }

    [Fact]
    public void GenerateReport_NullValue_WritesEmptyQuotedField()
    {
        // Arrange
        var table = new DataTable();
        table.Columns.Add("Col", typeof(string));
        table.Rows.Add([null]);

        // Act
        var lines = GenerateLines(table);

        // Assert
        Assert.Equal("\"\"", lines[1]);
    }

    [Fact]
    public void GenerateReport_ContentStartsWithUtf8Bom()
    {
        // Arrange
        var table = BuildTable(["Col"], ["v"]);

        // Act
        var report = new CsvSqlQueryReportGenerator().GenerateReport(table, new SqlQueryReportContext());

        // Assert
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, report.Content[..3]);
    }

    [Theory]
    [InlineData(typeof(int), -100, "\"-100\"")]
    [InlineData(typeof(long), -9_000_000_000L, "\"-9000000000\"")]
    [InlineData(typeof(short), (short)-42, "\"-42\"")]
    [InlineData(typeof(string), "-SUM(A1:A5)", "\"'-SUM(A1:A5)\"")]
    public void GenerateReport_ColumnStartingWithMinus_PrefixesOnlyNonNumeric(Type columnType, object value, string expected)
    {
        // Arrange — integer-like types format the same across cultures.
        var table = new DataTable();
        table.Columns.Add("Amount", columnType);
        table.Rows.Add(value);

        // Act
        var lines = GenerateLines(table);

        // Assert
        Assert.Equal(expected, lines[1]);
    }

    private static DataTable BuildTable(string[] columnNames, object[] rowValues)
    {
        var table = new DataTable();
        foreach (var name in columnNames)
        {
            table.Columns.Add(name, typeof(object));
        }

        table.Rows.Add(rowValues);
        return table;
    }

    private static string[] GenerateLines(DataTable table)
    {
        var report = new CsvSqlQueryReportGenerator().GenerateReport(table, new SqlQueryReportContext());
        var text = Encoding.UTF8.GetString(report.Content).TrimStart('\uFEFF');
        return text.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
    }
}

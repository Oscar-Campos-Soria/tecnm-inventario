using System.Net;
using ClosedXML.Excel;
using TecnmInventario.Api.Modules.BulkImport;

namespace TecnmInventario.Api.Tests.Integration;

// La plantilla descargada se llena y se sube sin borrar nada: el ejemplo y la ayuda no cuentan como equipos.
[Trait("Category", "Integration")]
public sealed class ImportTemplateTests : MaintenanceTestBase
{
    public ImportTemplateTests(PostgresContainerFixture fixture)
        : base(fixture) { }

    [DockerFact]
    public async Task PlantillaLlenada_SoloTraeLasFilasDelUsuario()
    {
        await using var env = await CreateEnvAsync();
        var response = await env.SendAsync(HttpMethod.Get, "/api/bulk-import/assets/template.xlsx");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var book = new XLWorkbook(new MemoryStream(await response.Content.ReadAsByteArrayAsync()));
        var sheet = book.Worksheets.First();
        sheet.Cell(2, 1).Value = "ZZ-PLANTILLA-1";
        sheet.Cell(2, 2).Value = "PC";
        using var filled = new MemoryStream();
        book.SaveAs(filled);

        var row = Assert.Single(AssetImportParser.Parse(new ImportFile("activos.xlsx", filled.ToArray())));
        Assert.Equal("ZZ-PLANTILLA-1", row[AssetImportParser.Code]);
    }
}

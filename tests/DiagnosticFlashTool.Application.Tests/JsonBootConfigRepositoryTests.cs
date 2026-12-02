using System.Text.Json;
using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Infrastructure.Configuration;
using Xunit;

namespace DiagnosticFlashTool.Application.Tests;

/// <summary>验证 BOOT 文件仓储的读写兼容性。</summary>
/// <remarks>
/// 覆盖旧版混合列表表示、新建文件保留模板字段，以及保存已有配置时只更新 <c>flow</c>。
/// </remarks>
public sealed class JsonBootConfigRepositoryTests : IDisposable
{
    private readonly string _tempDirectory = Path.Combine(
        Path.GetTempPath(),
        "DiagnosticFlashTool.Tests",
        Guid.NewGuid().ToString("N"));

    [Fact]
    public void Save_ExistingConfig_ReplacesOnlyFlow()
    {
        var repository = CreateRepository();
        var path = Path.Combine(_tempDirectory, "source.json");
        File.WriteAllText(
            path,
            """
            {
              "name": "source",
              "scripts": [{ "id": "script-1", "extension": "keep" }],
              "customRoot": { "enabled": true },
              "flow": [{ "id": 1, "name": "old", "customStep": "replace" }]
            }
            """);

        repository.Save(
            "source.json",
            new BootConfig
            {
                Name = "must-not-replace-source-name",
                Flow = [new FlashStepConfig { Id = 1, Name = "new", Service = "0x10" }]
            });

        using var saved = JsonDocument.Parse(File.ReadAllText(path));
        var root = saved.RootElement;
        Assert.Equal("source", root.GetProperty("name").GetString());
        Assert.Equal("keep", root.GetProperty("scripts")[0].GetProperty("extension").GetString());
        Assert.True(root.GetProperty("customRoot").GetProperty("enabled").GetBoolean());
        Assert.Equal("new", root.GetProperty("flow")[0].GetProperty("name").GetString());
    }

    [Fact]
    public void LoadAndSave_LegacyStringLists_ReadsMixedValuesAndSavesArrays()
    {
        var repository = CreateRepository();
        var path = Path.Combine(_tempDirectory, "legacy.json");
        File.WriteAllText(
            path,
            """
            {
              "flow": [
                {
                  "extend": "0x10",
                  "verify": ["response", 123, true, false, null],
                  "algorithmParams": "legacy-option"
                }
              ]
            }
            """);

        var config = repository.Load("legacy.json");
        var step = Assert.Single(config.Flow);
        Assert.Equal(new[] { "0x10" }, step.Extend);
        Assert.Equal(new[] { "response", "123", "true", "false", "" }, step.Verify);
        Assert.Equal(new[] { "legacy-option" }, step.AlgorithmParams);

        repository.Save("legacy.json", config);

        using var saved = JsonDocument.Parse(File.ReadAllText(path));
        var savedStep = saved.RootElement.GetProperty("flow")[0];
        Assert.Equal("0x10", savedStep.GetProperty("extend")[0].GetString());
        Assert.Equal("123", savedStep.GetProperty("verify")[1].GetString());
        Assert.Equal("legacy-option", savedStep.GetProperty("algorithmParams")[0].GetString());
    }

    [Fact]
    public void LoadAndSave_NewConfig_WritesEditedFlowAndPreservesTemplateFields()
    {
        var repository = CreateRepository();
        var sourcePath = Path.Combine(_tempDirectory, "template.json");
        File.WriteAllText(
            sourcePath,
            """
            {
              // Older BOOT files can contain comments and trailing commas.
              "name": "template",
              "customRoot": { "version": 3 },
              "scripts": [{ "id": "script-1", "vendorOption": "keep" }],
              "flow": [{ "id": 1, "name": "original" }],
            }
            """);

        var config = repository.Load("template.json");
        config.Name = "project-a";
        Assert.Single(config.Flow).Name = "edited";
        repository.Save("project-a.json", config);

        var template = repository.Load("template.json");
        Assert.Equal("template", template.Name);
        Assert.Equal("original", Assert.Single(template.Flow).Name);
        using var saved = JsonDocument.Parse(File.ReadAllText(Path.Combine(_tempDirectory, "project-a.json")));
        var root = saved.RootElement;
        Assert.Equal("project-a", root.GetProperty("name").GetString());
        Assert.Equal(3, root.GetProperty("customRoot").GetProperty("version").GetInt32());
        Assert.Equal("keep", root.GetProperty("scripts")[0].GetProperty("vendorOption").GetString());
        Assert.Equal("edited", root.GetProperty("flow")[0].GetProperty("name").GetString());
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, recursive: true);
        }
    }

    private JsonBootConfigRepository CreateRepository()
    {
        Directory.CreateDirectory(_tempDirectory);
        return new JsonBootConfigRepository(new AppConfigurationPaths
        {
            BootConfigDirectoryOverride = _tempDirectory
        });
    }
}

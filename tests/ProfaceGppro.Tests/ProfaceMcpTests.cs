using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Xunit;

namespace ProfaceGppro.Tests;

public sealed class ProfaceMcpTests
{
    private static string RepoRoot =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    private static string McpExePath
    {
        get
        {
            var rel = Path.Combine(RepoRoot, "src", "ProfaceGppro.McpServer", "bin", "Release", "net8.0", "proface-gpproex-mcp.exe");
            if (File.Exists(rel)) return rel;
            return Path.Combine(RepoRoot, "src", "ProfaceGppro.McpServer", "bin", "Debug", "net8.0", "proface-gpproex-mcp.exe");
        }
    }

    private sealed class McpSession : IAsyncDisposable
    {
        private readonly Process _proc;
        private int _nextId = 1;

        public McpSession()
        {
            var psi = new ProcessStartInfo
            {
                FileName = McpExePath,
                WorkingDirectory = Path.GetDirectoryName(McpExePath)!,
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardInputEncoding = new UTF8Encoding(false),
                StandardOutputEncoding = new UTF8Encoding(false),
                CreateNoWindow = true
            };
            _proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start proface-gpproex-mcp.exe");
        }

        public async Task<JsonElement> RequestAsync(string method, object? @params = null)
        {
            int id = _nextId++;
            var payload = new Dictionary<string, object?>
            {
                ["jsonrpc"] = "2.0",
                ["id"] = id,
                ["method"] = method
            };
            if (@params != null) payload["params"] = @params;

            string line = JsonSerializer.Serialize(payload);
            await _proc.StandardInput.WriteLineAsync(line);
            await _proc.StandardInput.FlushAsync();

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(90));
            string? respLine = await _proc.StandardOutput.ReadLineAsync(cts.Token);
            Assert.NotNull(respLine);

            using var doc = JsonDocument.Parse(respLine!);
            var root = doc.RootElement.Clone();
            Assert.False(root.TryGetProperty("error", out var err), $"JSON-RPC error: {err}");
            return root.GetProperty("result");
        }

        public async Task NotifyAsync(string method)
        {
            string line = JsonSerializer.Serialize(new { jsonrpc = "2.0", method });
            await _proc.StandardInput.WriteLineAsync(line);
            await _proc.StandardInput.FlushAsync();
        }

        public async Task<JsonElement> CallToolAsync(string name, object? arguments = null)
        {
            var res = await RequestAsync("tools/call", new { name, arguments = arguments ?? new { } });
            bool isError = res.TryGetProperty("isError", out var ie) && ie.GetBoolean();
            string text = res.GetProperty("content")[0].GetProperty("text").GetString() ?? "";
            Assert.False(isError, $"Tool '{name}' returned error: {text}");
            using var doc = JsonDocument.Parse(text);
            return doc.RootElement.Clone();
        }

        public ValueTask DisposeAsync()
        {
            try
            {
                _proc.StandardInput.Close();
                if (!_proc.WaitForExit(3000)) _proc.Kill(entireProcessTree: true);
            }
            catch { }
            _proc.Dispose();
            return ValueTask.CompletedTask;
        }
    }

    [Fact]
    public async Task McpProtocol_ToolsResourcesPrompts_And_DoctorCatalogs_Work()
    {
        await using var mcp = new McpSession();

        // 1. Handshake
        var init = await mcp.RequestAsync("initialize", new
        {
            protocolVersion = "2024-11-05",
            capabilities = new { },
            clientInfo = new { name = "xunit-verifier", version = "1.0" }
        });
        Assert.Equal("proface-gpproex-mcp", init.GetProperty("serverInfo").GetProperty("name").GetString());
        await mcp.NotifyAsync("notifications/initialized");

        // 2. Tools list (22 tools)
        var toolsRes = await mcp.RequestAsync("tools/list");
        var tools = toolsRes.GetProperty("tools");
        Assert.Equal(22, tools.GetArrayLength());

        // 3. Resources list & read
        var resList = await mcp.RequestAsync("resources/list");
        Assert.Equal(3, resList.GetProperty("resources").GetArrayLength());
        var resRead = await mcp.RequestAsync("resources/read", new { uri = "proface://guide/architecture-and-addresses" });
        Assert.Contains("MIT_SLMP", resRead.GetProperty("contents")[0].GetProperty("text").GetString());

        // 4. Prompts list & get
        var promptList = await mcp.RequestAsync("prompts/list");
        Assert.Equal(3, promptList.GetProperty("prompts").GetArrayLength());
        var promptGet = await mcp.RequestAsync("prompts/get", new { name = "design_industrial_hmi_project", arguments = new { process_name = "Test Line" } });
        Assert.Contains("Test Line", promptGet.GetProperty("messages")[0].GetProperty("content").GetProperty("text").GetString());

        // 5. Doctor + live HMI/PLC catalogs
        var doctor = await mcp.CallToolAsync("gppro_doctor");
        Assert.Equal("healthy", doctor.GetProperty("status").GetString());
        Assert.True(doctor.GetProperty("hmi_models_count").GetInt32() >= 200);
        Assert.True(doctor.GetProperty("plc_drivers_count").GetInt32() >= 100);

        var models = await mcp.CallToolAsync("gppro_list_models", new { query = "GP-4601", limit = 5 });
        Assert.True(models.GetProperty("count").GetInt32() >= 1);
        Assert.Equal(800, models.GetProperty("models")[0].GetProperty("width").GetInt32());
        Assert.Equal(600, models.GetProperty("models")[0].GetProperty("height").GetInt32());

        var drivers = await mcp.CallToolAsync("gppro_list_drivers", new { maker = "Siemens", port = "TCP", limit = 10 });
        Assert.True(drivers.GetProperty("count").GetInt32() >= 1);

        var partTypes = await mcp.CallToolAsync("gppro_list_part_types");
        Assert.True(partTypes.GetProperty("count").GetInt32() >= 18);
    }

    [Fact]
    public async Task EndToEnd_CreateEditInspectVerifyConvert_PrxAndPrxe_Work()
    {
        string workDir = Path.Combine(Path.GetTempPath(), $"proface_mcp_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(workDir);
        string prxPath = Path.Combine(workDir, "e2e_modbus.prx");
        string prxePath = Path.Combine(workDir, "e2e_siemens.prxe");
        string csvPath = Path.Combine(workDir, "symbols.csv");

        try
        {
            await using var mcp = new McpSession();

            // 1. Create Modbus TCP project (.prx)
            var created = await mcp.CallToolAsync("gppro_create_project", new
            {
                project_path = prxPath,
                hmi_model = "GP-4601T",
                plc_driver = "MOD_GRE",
                port = "TCP",
                initial_screen_title = "E2E_Home",
                initial_screen_bg = "#0F172A",
                comment = "E2E Modbus Test"
            });
            Assert.True(File.Exists(prxPath));
            Assert.True(created.GetProperty("error_check").GetProperty("passed").GetBoolean());

            // 2. Add Screen 2 & Window 1
            await mcp.CallToolAsync("gppro_upsert_screen", new { project_path = prxPath, screen_type = "Base", screen_number = 2, title = "E2E_Settings", bg_color = "#1E293B" });
            await mcp.CallToolAsync("gppro_upsert_screen", new { project_path = prxPath, screen_type = "Window", screen_number = 1, title = "E2E_Popup", width = 320, height = 180 });

            // 3. Add rich parts on Screen 1
            var added = await mcp.CallToolAsync("gppro_add_parts", new
            {
                project_path = prxPath,
                screen_number = 1,
                parts = new object[]
                {
                    new { type = "rectangle", x = 0, y = 0, width = 800, height = 50, fill_color = "#0F2942", border_color = "#38BDF8" },
                    new { type = "text", x = 20, y = 12, width = 300, height = 28, text = "Modbus TCP E2E", fore_color = "#FFFFFF", font_size = 18 },
                    new { type = "bit_switch", x = 30, y = 80, width = 130, height = 48, address = "[PLC1]000001", action = "reverse", lamp_enabled = true, lamp_address = "[PLC1]000002", label_off = "OFF", label_on = "ON", color_off = "#334155", color_on = "#16A34A" },
                    new { type = "numeric_display", x = 200, y = 80, width = 160, height = 48, address = "[PLC1]400001", digits = 5, decimal_places = 1, allow_input = true, input_min = 0, input_max = 1000 },
                    new { type = "screen_switch", x = 600, y = 520, width = 160, height = 44, target_screen = 2, label = "Settings", color = "#0284C7" }
                }
            });
            Assert.Equal(5, added.GetProperty("added_count").GetInt32());
            Assert.True(added.GetProperty("error_check").GetProperty("passed").GetBoolean());

            // 4. Inspect screen, update part, delete part
            var scr1 = await mcp.CallToolAsync("gppro_inspect_screen", new { project_path = prxPath, screen_number = 1 });
            Assert.Equal(5, scr1.GetProperty("part_count").GetInt32());

            await mcp.CallToolAsync("gppro_update_part", new { project_path = prxPath, screen_number = 1, index = 1, updates = new { text = "Updated Title", x = 24 } });
            await mcp.CallToolAsync("gppro_delete_parts", new { project_path = prxPath, screen_number = 1, indices = new[] { 0 } });
            var scr1After = await mcp.CallToolAsync("gppro_inspect_screen", new { project_path = prxPath, screen_number = 1 });
            Assert.Equal(4, scr1After.GetProperty("part_count").GetInt32());

            // 5. Symbols + CSV export + Alarms + Sampling + Text Table
            var symRes = await mcp.CallToolAsync("gppro_upsert_symbols", new
            {
                project_path = prxPath,
                symbols = new object[]
                {
                    new { name = "RunCmd", data_type = "bit", address = "[PLC1]000001", comment = "Start Coil" },
                    new { name = "TempPV", data_type = "int16", address = "[PLC1]400001", comment = "Temperature" }
                }
            });
            Assert.Equal(2, symRes.GetProperty("created").GetInt32());
            Assert.Equal(0, symRes.GetProperty("warnings").GetArrayLength());

            await mcp.CallToolAsync("gppro_export_symbols_csv", new { project_path = prxPath, csv_path = csvPath });
            Assert.True(File.Exists(csvPath));
            string csvContent = await File.ReadAllTextAsync(csvPath);
            Assert.Contains("RunCmd", csvContent);
            Assert.Contains("TempPV", csvContent);

            var almRes = await mcp.CallToolAsync("gppro_upsert_alarms", new
            {
                project_path = prxPath,
                block = 1,
                bit_alarms = new object[]
                {
                    new { row = 1, address = "[PLC1]000010", trigger = "on", level = 3, text_table = 1, sub_display = 0, message = "High Temp Fault" },
                    new { row = 2, address = "[PLC1]000011", trigger = "off", level = 5, sub_display = 2, message = "Low Flow Interlock" }
                },
                word_alarms = new object[]
                {
                    new { row = 1, address = "[PLC1]400010", low = 10, high = 95, level = 4, text_table = 1, sub_display = 2, message = "Pressure Out Of Range" }
                }
            });
            Assert.Equal(2, almRes.GetProperty("bit_alarms_configured").GetInt32());
            Assert.Equal(1, almRes.GetProperty("word_alarms_configured").GetInt32());

            var smpRes = await mcp.CallToolAsync("gppro_configure_sampling", new
            {
                project_path = prxPath,
                group = 1,
                start_address = "[PLC1]400001",
                word_count = 3,
                occurrences = 120,
                blocks = 2,
                cycle_seconds = 2,
                comment = "E2E Trend Sampling"
            });
            Assert.Equal(1, smpRes.GetProperty("group").GetInt32());
            Assert.Equal(120, smpRes.GetProperty("occurrences").GetInt32());
            Assert.Equal(2, smpRes.GetProperty("blocks").GetInt32());
            Assert.Equal("s", smpRes.GetProperty("cycle_unit").GetString());
            Assert.Equal(2, smpRes.GetProperty("cycle_value").GetInt32());

            // Also verify 100ms-step sampling cycle + backup=false on Sampling Group 2
            var smp2Res = await mcp.CallToolAsync("gppro_configure_sampling", new
            {
                project_path = prxPath,
                group = 2,
                start_address = "[PLC1]400020",
                word_count = 2,
                occurrences = 60,
                blocks = 1,
                cycle_ms = 500,
                backup = false,
                comment = "Fast 500ms Sampling"
            });
            Assert.Equal(2, smp2Res.GetProperty("group").GetInt32());
            Assert.Equal("ms", smp2Res.GetProperty("cycle_unit").GetString());
            Assert.Equal(500, smp2Res.GetProperty("cycle_value").GetInt32());
            Assert.False(smp2Res.GetProperty("backup").GetBoolean());

            var txtRes = await mcp.CallToolAsync("gppro_upsert_text_table", new
            {
                project_path = prxPath,
                entries = new object[] { new { index = 1, text = "中文标题", en = "English Title", comment = "Title" } }
            });
            Assert.Equal(1, txtRes.GetProperty("upserted").GetInt32());

            // 5b. Re-open saved .prx via gppro_inspect_project and assert exact alarm + sampling round-trip fidelity
            var reInspected = await mcp.CallToolAsync("gppro_inspect_project", new { project_path = prxPath, load_screen_titles = false });
            var almBlocks = reInspected.GetProperty("alarms").GetProperty("blocks");
            Assert.Equal(1, almBlocks.GetArrayLength());
            var blk1 = almBlocks[0];
            Assert.Equal(1, blk1.GetProperty("block").GetInt32());
            var bitAlms = blk1.GetProperty("bit_alarms");
            Assert.Equal(2, bitAlms.GetArrayLength());
            Assert.Equal("on", bitAlms[0].GetProperty("trigger").GetString());
            Assert.Equal(3, bitAlms[0].GetProperty("level").GetInt32());
            Assert.Equal(1, bitAlms[0].GetProperty("text_table").GetInt32());
            Assert.Equal(0, bitAlms[0].GetProperty("sub_display").GetInt32());
            Assert.Equal("High Temp Fault", bitAlms[0].GetProperty("message").GetString());
            Assert.Equal("off", bitAlms[1].GetProperty("trigger").GetString());
            Assert.Equal(5, bitAlms[1].GetProperty("level").GetInt32());
            Assert.Equal(0, bitAlms[1].GetProperty("text_table").GetInt32());
            Assert.Equal(2, bitAlms[1].GetProperty("sub_display").GetInt32());
            Assert.Equal("Low Flow Interlock", bitAlms[1].GetProperty("message").GetString());

            var wordAlms = blk1.GetProperty("word_alarms");
            Assert.Equal(1, wordAlms.GetArrayLength());
            Assert.Equal(4, wordAlms[0].GetProperty("level").GetInt32());
            Assert.Equal(1, wordAlms[0].GetProperty("text_table").GetInt32());
            Assert.Equal(2, wordAlms[0].GetProperty("sub_display").GetInt32());
            Assert.Equal("Pressure Out Of Range", wordAlms[0].GetProperty("message").GetString());

            var smpGroups = reInspected.GetProperty("sampling_groups");
            Assert.Equal(2, smpGroups.GetArrayLength());
            Assert.Equal(3, smpGroups[0].GetProperty("word_count").GetInt32());
            Assert.Equal("constant_cycle", smpGroups[0].GetProperty("mode").GetString());
            Assert.Equal(120, smpGroups[0].GetProperty("occurrences").GetInt32());
            Assert.Equal(2, smpGroups[0].GetProperty("blocks").GetInt32());
            Assert.Equal("s", smpGroups[0].GetProperty("cycle_unit").GetString());
            Assert.Equal(2, smpGroups[0].GetProperty("cycle_value").GetInt32());
            Assert.Equal("E2E Trend Sampling", smpGroups[0].GetProperty("comment").GetString());

            Assert.Equal(2, smpGroups[1].GetProperty("group").GetInt32());
            Assert.Equal(2, smpGroups[1].GetProperty("word_count").GetInt32());
            Assert.Equal("constant_cycle", smpGroups[1].GetProperty("mode").GetString());
            Assert.Equal(60, smpGroups[1].GetProperty("occurrences").GetInt32());
            Assert.Equal("ms", smpGroups[1].GetProperty("cycle_unit").GetString());
            Assert.Equal(500, smpGroups[1].GetProperty("cycle_value").GetInt32());
            Assert.Equal(500, smpGroups[1].GetProperty("cycle_ms").GetInt32());
            Assert.False(smpGroups[1].GetProperty("backup").GetBoolean());
            Assert.Equal("Fast 500ms Sampling", smpGroups[1].GetProperty("comment").GetString());

            // 6. Native ErrorCheck + Designer.Frame --convert round-trip
            var errCheck = await mcp.CallToolAsync("gppro_error_check", new { project_path = prxPath });
            Assert.True(errCheck.GetProperty("passed").GetBoolean());
            Assert.Equal(0, errCheck.GetProperty("error_count").GetInt32());

            var conv = await mcp.CallToolAsync("gppro_convert_project", new { project_path = prxPath });
            Assert.True(conv.GetProperty("passed").GetBoolean(), $"Convert failed: {conv}");
            Assert.Equal(0, conv.GetProperty("exit_code").GetInt32());

            // 7. Verify .prxe format also works end-to-end (Siemens S7 Ethernet)
            var createdPrxe = await mcp.CallToolAsync("gppro_create_project", new
            {
                project_path = prxePath,
                hmi_model = "ST-6500T",
                plc_driver = "SIES7TCP",
                port = "TCP",
                comment = "S7 PRXE Test"
            });
            Assert.True(File.Exists(prxePath));
            Assert.Equal("prxe", createdPrxe.GetProperty("format").GetString());
            var convPrxe = await mcp.CallToolAsync("gppro_convert_project", new { project_path = prxePath });
            Assert.True(convPrxe.GetProperty("passed").GetBoolean());
        }
        finally
        {
            try { Directory.Delete(workDir, true); } catch { }
        }
    }

    [Fact]
    public async Task Flagship_SmartWaterPlant_Prx_Passes_Inspect_And_ErrorCheck()
    {
        string flagshipPrx = Path.Combine(RepoRoot, "examples", "smart_water_plant_gp4601t.prx");
        Assert.True(File.Exists(flagshipPrx), $"Flagship demo file missing: {flagshipPrx}");

        await using var mcp = new McpSession();
        var inspected = await mcp.CallToolAsync("gppro_inspect_project", new
        {
            project_path = flagshipPrx,
            include_error_check = true,
            load_screen_titles = true
        });

        Assert.Equal(800, inspected.GetProperty("hmi_plc").GetProperty("width").GetInt32());
        Assert.Equal(600, inspected.GetProperty("hmi_plc").GetProperty("height").GetInt32());
        Assert.Contains("GP-4601T", inspected.GetProperty("hmi_plc").GetProperty("hmi_model").GetString());
        Assert.True(inspected.GetProperty("screen_count").GetInt32() >= 5);
        Assert.True(inspected.GetProperty("error_check").GetProperty("passed").GetBoolean());
        Assert.Equal(0, inspected.GetProperty("error_check").GetProperty("error_count").GetInt32());
        Assert.Equal(0, inspected.GetProperty("error_check").GetProperty("warning_count").GetInt32());
        Assert.Equal(6, inspected.GetProperty("text_table_count").GetInt32());
        var smpGroups = inspected.GetProperty("sampling_groups");
        Assert.Equal(1, smpGroups.GetArrayLength());
        Assert.Equal(5, smpGroups[0].GetProperty("word_count").GetInt32());
        Assert.Equal("constant_cycle", smpGroups[0].GetProperty("mode").GetString());
        Assert.Equal(120, smpGroups[0].GetProperty("occurrences").GetInt32());
        Assert.Equal("s", smpGroups[0].GetProperty("cycle_unit").GetString());
        Assert.Equal(1, smpGroups[0].GetProperty("cycle_value").GetInt32());

        var almBlocks = inspected.GetProperty("alarms").GetProperty("blocks");
        Assert.Equal(1, almBlocks.GetArrayLength());
        var bitAlms = almBlocks[0].GetProperty("bit_alarms");
        Assert.Equal(8, bitAlms.GetArrayLength());
        int[] expectedLevels = { 1, 1, 1, 1, 2, 2, 2, 1 };
        for (int i = 0; i < 8; i++)
        {
            Assert.Equal("on", bitAlms[i].GetProperty("trigger").GetString());
            Assert.Equal(expectedLevels[i], bitAlms[i].GetProperty("level").GetInt32());
            Assert.Equal(0, bitAlms[i].GetProperty("sub_display").GetInt32());
            Assert.StartsWith($"E0{i + 1}:", bitAlms[i].GetProperty("message").GetString());
        }

        var scr1 = await mcp.CallToolAsync("gppro_inspect_screen", new { project_path = flagshipPrx, screen_type = "Base", screen_number = 1 });
        Assert.Equal("01_工艺总览", scr1.GetProperty("title").GetString());
        Assert.Equal(40, scr1.GetProperty("part_count").GetInt32());
    }

    [Fact]
    public async Task CliMode_RelativePathResolution_WorksFromAnyWorkingDirectory()
    {
        string workDir = Path.Combine(Path.GetTempPath(), $"proface_cli_rel_{Guid.NewGuid():N}");
        Directory.CreateDirectory(workDir);
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = McpExePath,
                Arguments = "cli gppro_create_project \"{\\\"project_path\\\":\\\"sub/rel_demo.prx\\\",\\\"hmi_model\\\":\\\"GP-4601T\\\",\\\"plc_driver\\\":\\\"MOD_GRE\\\",\\\"port\\\":\\\"TCP\\\"}\"",
                WorkingDirectory = workDir,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = new UTF8Encoding(false),
                CreateNoWindow = true
            };
            using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start CLI mode.");
            string stdout = await proc.StandardOutput.ReadToEndAsync();
            string stderr = await proc.StandardError.ReadToEndAsync();
            Assert.True(proc.WaitForExit(60000), "CLI mode timed out.");
            Assert.True(proc.ExitCode == 0, $"CLI failed (exit={proc.ExitCode}): {stderr}\n{stdout}");

            string expectedPrx = Path.Combine(workDir, "sub", "rel_demo.prx");
            Assert.True(File.Exists(expectedPrx), $"Relative path was not resolved against caller CWD: {expectedPrx}");
            using var doc = JsonDocument.Parse(stdout);
            Assert.True(doc.RootElement.GetProperty("error_check").GetProperty("passed").GetBoolean());
        }
        finally
        {
            try { Directory.Delete(workDir, true); } catch { }
        }
    }
}

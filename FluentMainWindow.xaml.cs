using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using ETABSv1;
using EtabsWindAutomation;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxImage = System.Windows.MessageBoxImage;
using MessageBoxResult = System.Windows.MessageBoxResult;

namespace AdvatechEtabsPlugin;

public partial class FluentMainWindow : FluentWindow
{
    private cSapModel? _sapModel;
    private cPluginCallback? _pluginCallback;

    private LoadPatternCreator? _patCreator;
    private LoadCaseCreator? _caseCreator;
    private LoadAssigner? _assigner;
    private LoadCombinationCreator? _comboCreator;

    private readonly List<SlabData> _currentSlabs = new();
    private bool _initializing = true;

    public FluentMainWindow()
    {
        FluentThemeHelper.ApplyToWindow(this, ApplicationTheme.Dark);
        InitializeComponent();
        _initializing = false;
        UpdateSeismicSummary();
        Closed += (_, _) =>
        {
            try { _pluginCallback?.Finish(0); }
            catch { }
        };
    }

    public void SetSapModel(ref cSapModel sapModel, ref cPluginCallback callback)
    {
        _sapModel = sapModel;
        _pluginCallback = callback;

        _patCreator = new LoadPatternCreator(_sapModel);
        _caseCreator = new LoadCaseCreator(_sapModel);
        _assigner = new LoadAssigner(_sapModel);
        _comboCreator = new LoadCombinationCreator(_sapModel);

        RefreshModelStatus();
        Log("Plugin connected to ETABS model.");
        Log($"Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
    }

    private void RefreshModelStatus()
    {
        if (_sapModel == null)
        {
            ModelStatusBanner.Severity = InfoBarSeverity.Warning;
            ModelStatusBanner.Title = "Not Connected";
            ModelStatusBanner.Message = "ETABS model handle is not attached.";
            return;
        }

        try
        {
            string file = Path.GetFileName(_sapModel.GetModelFilename(true));
            if (string.IsNullOrWhiteSpace(file)) file = "(Unsaved Model)";
            string units = _sapModel.GetPresentUnits().ToString();
            bool locked = _sapModel.GetModelIsLocked();

            ModelStatusBanner.Severity = locked ? InfoBarSeverity.Warning : InfoBarSeverity.Success;
            ModelStatusBanner.Title = locked ? "Connected (Model Locked)" : "Connected to ETABS";
            ModelStatusBanner.Message = locked
                ? $"{file}  •  Units: {units}  •  Model is locked: review results and unlock manually in ETABS before modifying."
                : $"{file}  •  Units: {units}  •  Unlocked & ready for verified model operations.";
        }
        catch (Exception ex)
        {
            ModelStatusBanner.Severity = InfoBarSeverity.Warning;
            ModelStatusBanner.Title = "Connected (Metadata Partial)";
            ModelStatusBanner.Message = ex.Message;
        }
    }

    private void OnThemeToggled(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        var theme = ThemeToggle.IsChecked == true ? ApplicationTheme.Dark : ApplicationTheme.Light;
        FluentThemeHelper.ApplyToWindow(this, theme);
    }

    private void OnZoneChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        UpdateSeismicSummary();
    }

    private void OnSysChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || TxtR == null) return;
        double r = CbSys.SelectedIndex switch
        {
            0 => 3.0,
            1 => 5.0,
            2 => 4.0,
            3 => 5.0,
            4 => 3.0,
            5 => 5.0,
            6 => 4.0,
            7 => 1.5,
            _ => 3.0
        };
        TxtR.Text = r.ToString("F1", CultureInfo.InvariantCulture);
        UpdateSeismicSummary();
    }

    private void OnOccChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || TxtLL == null) return;
        double[] llLookup = { 2.0, 4.0, 4.0, 4.0, 5.0, 7.5, 12.0, 4.0 };
        if (CbOcc.SelectedIndex >= 0 && CbOcc.SelectedIndex < llLookup.Length)
            TxtLL.Text = llLookup[CbOcc.SelectedIndex].ToString("F1", CultureInfo.InvariantCulture);
    }

    private void UpdateSeismicSummary()
    {
        if (TxtSeismicSummary == null) return;
        try
        {
            var cfg = BuildConfig(checkLock: false);
            string summary = SeismicHelper.GetSummary(cfg);
            TxtSeismicSummary.Text = summary;
            if (_sapModel != null)
                Log($"Zone updated -> {summary}");
        }
        catch { }
    }

    private BuildingConfig BuildConfig(bool checkLock = true)
    {
        if (checkLock && _sapModel != null && _sapModel.GetModelIsLocked())
            throw new InvalidOperationException("Review results and unlock the model manually.");

        static double Read(Wpf.Ui.Controls.TextBox field, string label)
        {
            if (!double.TryParse(field.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out double value) &&
                !double.TryParse(field.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                throw new ArgumentException($"Invalid {label}. Enter a finite nonnegative number.");
            if (!double.IsFinite(value) || value < 0)
                throw new ArgumentException($"Invalid {label}. Enter a finite nonnegative number.");
            return value;
        }

        double rVal = Read(TxtR, "R");
        double dampPct = Read(TxtDamp, "damping");
        if (rVal <= 0 || dampPct <= 0 || dampPct > 30 ||
            !int.TryParse(TxtModes.Text, out int nModes) || nModes < 1)
            throw new ArgumentException("Check R, damping and mode count.");

        double ll = Read(TxtLL, "floor live load");
        double sdl = Read(TxtSDL, "SDL");
        double roofLL = Read(TxtRoofLL, "roof live load");
        double clad = Read(TxtCladding, "cladding load");
        double par = Read(TxtParapet, "parapet load");

        SeismicZone zone = CbZone.SelectedIndex switch
        {
            0 => SeismicZone.II,
            1 => SeismicZone.III,
            2 => SeismicZone.IV,
            3 => SeismicZone.V,
            _ => SeismicZone.III
        };
        SiteClass soil = CbSoil.SelectedIndex switch
        {
            0 => SiteClass.Type_I_Hard,
            1 => SiteClass.Type_II_Medium,
            2 => SiteClass.Type_III_Soft,
            _ => SiteClass.Type_II_Medium
        };
        ImportanceFactor imp = CbImp.SelectedIndex switch
        {
            0 => ImportanceFactor.Cat_III_Normal,
            1 => ImportanceFactor.Cat_II_Important,
            2 => ImportanceFactor.Cat_I_Critical,
            _ => ImportanceFactor.Cat_III_Normal
        };
        StructuralSystem sys = CbSys.SelectedIndex switch
        {
            0 => StructuralSystem.RC_OMRF,
            1 => StructuralSystem.RC_SMRF,
            2 => StructuralSystem.RC_ShearWall_OMRF,
            3 => StructuralSystem.RC_ShearWall_SMRF,
            4 => StructuralSystem.Steel_OMRF,
            5 => StructuralSystem.Steel_SMRF,
            6 => StructuralSystem.Steel_CBF,
            7 => StructuralSystem.UnreinforcedMasonry,
            _ => StructuralSystem.RC_SMRF
        };

        return new BuildingConfig
        {
            Zone = zone,
            SoilType = soil,
            Importance = imp,
            StructSystem = sys,
            R = rVal,
            DampingRatio = dampPct / 100.0,
            NumberOfModes = Math.Max(6, nModes),
            LiveLoad = ll,
            SDL = sdl,
            RoofLiveLoad = roofLL,
            CladdingLoad_kNm = clad,
            ParapetLoad_kNm = par,
            PatternDead = string.IsNullOrWhiteSpace(TxtPDead.Text) ? "DEAD" : TxtPDead.Text.Trim(),
            PatternSDL = string.IsNullOrWhiteSpace(TxtPSDL.Text) ? "SDL" : TxtPSDL.Text.Trim(),
            PatternLive = string.IsNullOrWhiteSpace(TxtPLive.Text) ? "LIVE" : TxtPLive.Text.Trim(),
            CaseEQX = string.IsNullOrWhiteSpace(TxtPEQX.Text) ? "EQX_RS" : TxtPEQX.Text.Trim(),
            CaseEQY = string.IsNullOrWhiteSpace(TxtPEQY.Text) ? "EQY_RS" : TxtPEQY.Text.Trim(),
        };
    }

    private void RunGuarded(string title, Action<BuildingConfig> work)
    {
        if (_sapModel == null)
        {
            LogError("Not connected to ETABS.");
            return;
        }

        MainTabs.SelectedItem = TabLoads;
        SetBusy(true);
        try
        {
            var cfg = BuildConfig(checkLock: true);
            work(cfg);
            RefreshModelStatus();
        }
        catch (Exception ex)
        {
            LogError($"{title} failed: {ex.Message}");
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void SetBusy(bool busy)
    {
        Cursor = busy ? System.Windows.Input.Cursors.Wait : null;
        StepsPanel.IsEnabled = !busy;
    }

    private void BtnStep1_Click(object sender, RoutedEventArgs e) =>
        RunGuarded("Create Load Patterns", cfg => Log("\n" + _patCreator!.CreateAllPatterns(cfg)));

    private void BtnStep2_Click(object sender, RoutedEventArgs e) =>
        RunGuarded("Create Load Cases", cfg => Log("\n" + _caseCreator!.CreateAllCases(cfg)));

    private void BtnStep3_Click(object sender, RoutedEventArgs e) =>
        RunGuarded("Assign Gravity Loads", cfg =>
        {
            if (ConfirmGravity()) Log("\n" + _assigner!.AssignAllLoads(cfg));
        });

    private void BtnStep4_Click(object sender, RoutedEventArgs e) =>
        RunGuarded("Create Load Combinations", cfg => Log("\n" + _comboCreator!.CreateAllCombinations(cfg)));

    private void BtnRunAll_Click(object sender, RoutedEventArgs e)
    {
        if (!ConfirmGravity()) return;
        RunGuarded("Run All", cfg =>
        {
            Log("\n==========================================");
            Log("  IS 875 + IS 1893:2016 Load Automation");
            Log($"  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            Log("==========================================");

            _caseCreator!.VerifySpectrum(cfg);
            Log("\n" + _patCreator!.CreateAllPatterns(cfg));
            Log("\n" + _caseCreator.CreateAllCases(cfg));
            Log("\n" + _assigner!.AssignAllLoads(cfg));
            Log("\n" + _comboCreator!.CreateAllCombinations(cfg));

            Log("\n[DONE] All steps complete. Refresh the ETABS view and verify.");
            Log("   - Mass source unchanged. Review seismic weight in Define > Mass Source.");
            Log("   - Apply IS 875 Part 3 wind pressures via the Wind Automation tab.");
        });
    }

    private void BtnRunWind_Click(object sender, RoutedEventArgs e)
    {
        if (_sapModel == null)
        {
            AppendWindLog("Not connected to ETABS.");
            return;
        }

        MainTabs.SelectedItem = TabWind;
        try
        {
            AppendWindLog($"Running wind automation at {DateTime.Now:yyyy-MM-dd HH:mm:ss}...");
            if (MessageBox.Show(
                "Apply configured wind forces, patterns, loads, modifiers and combinations? " +
                "Verify settings and backup first. Reanalyse after changes.",
                "Wind automation",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No) != MessageBoxResult.Yes)
                return;

            WindPluginRunner.Run(_sapModel);

            var logPath = Path.Combine(AppContext.BaseDirectory, "wind-automation-log.txt");
            var logText = File.Exists(logPath)
                ? File.ReadAllText(logPath)
                : "Wind automation completed, but no log file was found.";

            TxtWindLog.Text = logText;
            TxtWindLog.ScrollToEnd();
            Log("\n" + logText);
            RefreshModelStatus();
        }
        catch (Exception ex)
        {
            WindPluginRunner.TryWriteFailureLog(ex);
            AppendWindLog("Wind automation failed: " + ex.Message);
            LogError("Wind automation failed: " + ex.Message);
        }
    }

    private void OnSlabInputChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        InvalidateSlabScreening();
    }

    private void OnSlabCoverChanged(object sender, TextChangedEventArgs e)
    {
        if (_initializing) return;
        InvalidateSlabScreening();
    }

    private void InvalidateSlabScreening()
    {
        _currentSlabs.Clear();
        if (GridSlabs != null) GridSlabs.ItemsSource = null;
        ClearSlabDetails();
        if (BtnPushAllSlabs != null) BtnPushAllSlabs.IsEnabled = false;
    }

    private void BtnExtractSlabs_Click(object sender, RoutedEventArgs e)
    {
        if (_sapModel == null)
        {
            MessageBox.Show("ETABS model is not attached.", "Slab Designer", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!double.TryParse(TxtSlabCover.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double cover) ||
            cover < 20 || cover > 75)
        {
            MessageBox.Show("Clear cover must be between 20 mm and 75 mm.", "Slab Designer", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        MainTabs.SelectedItem = TabSlabs;
        try
        {
            BtnPushAllSlabs.IsEnabled = false;
            _currentSlabs.Clear();
            ClearSlabDetails();

            var extractor = new EtabsDataExtractor(_sapModel)
            {
                UserFy = ParseFy((CmbSlabFy.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Fe500 (500)"),
                UserCover = cover,
                UserBarDiaMain = ParseSelectedInt(CmbSlabBarMain, 10),
                UserBarDiaDist = ParseSelectedInt(CmbSlabBarDist, 8),
            };

            _currentSlabs.AddRange(extractor.ExtractSlabs());
            var rows = new List<SlabGridRow>(_currentSlabs.Count);

            foreach (var slab in _currentSlabs)
            {
                SlabDesignEngine.DesignSlab(slab);
                rows.Add(SlabGridRow.From(slab));
            }

            GridSlabs.ItemsSource = rows;
            if (rows.Count > 0) GridSlabs.SelectedIndex = 0;

            BtnPushAllSlabs.IsEnabled = _currentSlabs.Exists(s => s.CanPush);

            if (_currentSlabs.Count == 0)
            {
                MessageBox.Show("No slabs found in the ETABS model.", "Slab Designer", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                Log($"Preliminary slab screening: {_currentSlabs.Count} panel(s); review results before use.");
            }
        }
        catch (Exception ex)
        {
            LogError("Slab design failed: " + ex.Message);
            MessageBox.Show("Slab design failed:" + Environment.NewLine + ex.Message, "Slab Designer", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void GridSlabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (GridSlabs.SelectedItem is not SlabGridRow row)
        {
            ClearSlabDetails();
            return;
        }

        var slab = row.Slab;
        LblSlabName.Text = "Slab: " + slab.Name;
        LblSlabThickness.Text = $"Model: {slab.ModelThickness:F1} mm; trial: {slab.Thickness:F1} mm";
        LblSlabStatus.Text = "Status: " + slab.DesignStatus;
        LblSlabMaterials.Text = $"fck={slab.Fck:F0} MPa, fy={slab.Fy:F0} MPa, cover={slab.Cover:F0} mm";
        LblSlabTopSteel.Text = $"Top steel: X {slab.Bars_x_top}; Y {slab.Bars_y_top}";
        LblSlabBottomSteel.Text = $"Bottom steel: X {slab.Bars_x_bot}; Y {slab.Bars_y_bot}";
        LblSlabNotes.Text = "Notes: " + slab.Notes;
        BtnPushSelectedSlab.IsEnabled = slab.CanPush;
    }

    private void ClearSlabDetails()
    {
        if (LblSlabName == null) return;
        LblSlabName.Text = "Select a slab";
        LblSlabThickness.Text = "Thickness: -";
        LblSlabStatus.Text = "Status: -";
        LblSlabMaterials.Text = "Materials: -";
        LblSlabTopSteel.Text = "Top steel: -";
        LblSlabBottomSteel.Text = "Bottom steel: -";
        LblSlabNotes.Text = "Notes: -";
        BtnPushSelectedSlab.IsEnabled = false;
    }

    private void BtnPushSelectedSlab_Click(object sender, RoutedEventArgs e)
    {
        if (_sapModel == null)
        {
            MessageBox.Show("ETABS model is not attached.", "Slab Designer", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (GridSlabs.SelectedItem is not SlabGridRow row)
        {
            MessageBox.Show("Select a slab first.", "Slab Designer", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var slab = row.Slab;
        if (!slab.CanPush || !ConfirmSlabs(1)) return;
        new EtabsModelUpdater(_sapModel).PushOptimizedThickness(slab);
        RefreshSlabRows();
    }

    private void BtnPushAllSlabs_Click(object sender, RoutedEventArgs e)
    {
        if (_sapModel == null)
        {
            MessageBox.Show("ETABS model is not attached.", "Slab Designer", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var eligible = _currentSlabs.FindAll(s => s.CanPush);
        if (eligible.Count == 0 || !ConfirmSlabs(eligible.Count)) return;

        var updater = new EtabsModelUpdater(_sapModel);
        int ok = 0, fail = 0;
        var failures = new StringBuilder();

        foreach (var slab in eligible)
        {
            var (success, message) = updater.PushOptimizedThicknessSilent(slab);
            if (success) ok++;
            else
            {
                fail++;
                failures.AppendLine(message);
            }
        }

        updater.TryRefreshView();
        RefreshSlabRows();

        string summary = $"Applied {ok} increase(s); {_currentSlabs.Count - eligible.Count} ineligible panel(s) skipped.";
        if (fail > 0)
            summary += Environment.NewLine + $"{fail} slab(s) failed:" + Environment.NewLine + failures;

        MessageBox.Show(summary,
            fail == 0 ? "Push Complete" : "Push Completed with Errors",
            MessageBoxButton.OK,
            fail == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void RefreshSlabRows()
    {
        var selectedSlab = (GridSlabs.SelectedItem as SlabGridRow)?.Slab;
        var rows = new List<SlabGridRow>(_currentSlabs.Count);
        foreach (var slab in _currentSlabs)
            rows.Add(SlabGridRow.From(slab));

        GridSlabs.ItemsSource = null;
        GridSlabs.ItemsSource = rows;
        if (selectedSlab != null)
            GridSlabs.SelectedItem = rows.Find(r => ReferenceEquals(r.Slab, selectedSlab));

        BtnPushAllSlabs.IsEnabled = _currentSlabs.Exists(s => s.CanPush);
    }

    private static bool ConfirmGravity() => MessageBox.Show(
        "Replace SDL and live uniform loads on eligible floor slabs and SDL distributed loads on perimeter beams? " +
        "Confirm story levels, perimeter, patterns and backup first. Reanalyse after changes.",
        "Apply gravity loads",
        MessageBoxButton.YesNo,
        MessageBoxImage.Warning,
        MessageBoxResult.No) == MessageBoxResult.Yes;

    private static bool ConfirmSlabs(int count) => MessageBox.Show(
        $"Apply {count} preliminary thickness increase(s)? Confirm independent engineering checks " +
        "and a backup. New thin-shell sections do not copy modifiers. Recheck properties and reanalyse.",
        "Apply slab sections",
        MessageBoxButton.YesNo,
        MessageBoxImage.Warning,
        MessageBoxResult.No) == MessageBoxResult.Yes;

    private static double ParseFy(string item)
    {
        int open = item.IndexOf('(');
        int close = item.IndexOf(')');
        if (open >= 0 && close > open &&
            double.TryParse(item.Substring(open + 1, close - open - 1), out double value))
            return value;
        return 500.0;
    }

    private static int ParseSelectedInt(ComboBox combo, int fallback)
    {
        string? text = (combo.SelectedItem as ComboBoxItem)?.Content?.ToString();
        return int.TryParse(text, out int value) ? value : fallback;
    }

    private void Log(string msg)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(() => Log(msg));
            return;
        }
        TxtLoadLog.AppendText(msg + Environment.NewLine);
        TxtLoadLog.ScrollToEnd();
    }

    private void LogError(string msg) => Log("  [ERROR] " + msg);

    private void AppendWindLog(string msg)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(() => AppendWindLog(msg));
            return;
        }
        TxtWindLog.AppendText(msg + Environment.NewLine);
        TxtWindLog.ScrollToEnd();
    }

    private sealed class SlabGridRow
    {
        public required SlabData Slab { get; init; }
        public required string Name { get; init; }
        public required string TypeText { get; init; }
        public required string Dimensions { get; init; }
        public required string ThicknessText { get; init; }
        public required string AstDisplay { get; init; }
        public required string BarsDisplay { get; init; }
        public required string Status { get; init; }

        public static SlabGridRow From(SlabData slab)
        {
            bool topGoverns = slab.Type == SlabType.Cantilever || slab.Ast_x_top > slab.Ast_x_bot;
            double astDisplay = topGoverns ? slab.Ast_x_top : slab.Ast_x_bot;
            string barsDisplay = topGoverns ? slab.Bars_x_top : slab.Bars_x_bot;
            return new SlabGridRow
            {
                Slab = slab,
                Name = slab.Name,
                TypeText = slab.Type.ToString(),
                Dimensions = $"{slab.Lx:F0} x {slab.Ly:F0}",
                ThicknessText = slab.Thickness > 0 ? slab.Thickness.ToString("F1") : "-",
                AstDisplay = slab.DesignStatus == "CANDIDATE" ? astDisplay.ToString("F0") : "-",
                BarsDisplay = barsDisplay,
                Status = slab.DesignStatus
            };
        }
    }
}

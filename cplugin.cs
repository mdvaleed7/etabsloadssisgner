using ETABSv1;
using System;
using System.Windows;

namespace OptiStruct.LoadsDesigner
{
    public class cPlugin : cPluginContract
    {
        private static string _version = "2.1";

        public int Info(ref string Text)
        {
            Text =
                "OptiStruct Loads Designer  v" + _version + " (Windows WPF)" + Environment.NewLine +
                Environment.NewLine +
                "Building Configuration" + Environment.NewLine +
                "  - Seismic zone, soil type, importance factor I, R factor" + Environment.NewLine +
                "  - Occupancy-based live load, SDL, cladding, parapet" + Environment.NewLine +
                Environment.NewLine +
                "Load Definition" + Environment.NewLine +
                "  - Create load patterns, cases, gravity assignments, and combinations" + Environment.NewLine +
                "  - IS 875 Part 5 ULS and IS 456 service combinations" + Environment.NewLine +
                Environment.NewLine +
                "Wind Automation" + Environment.NewLine +
                "  - IS 875 Part 3 wind story forces from wind-settings.json" + Environment.NewLine +
                "  - Load patterns, cases, point loads, optional rules, and combinations" + Environment.NewLine +
                Environment.NewLine +
                "Slab Designer" + Environment.NewLine +
                "  - Extracts ETABS slab panels, screens trial panels under limited IS 456:2000 assumptions; independent verification is required.";
            return 0;
        }

        public void Main(ref cSapModel sapModel, ref cPluginCallback pluginCallback)
        {
            var hostCallback = pluginCallback;
            var completion = new PluginCompletion(hostCallback is null ? null : code => hostCallback.Finish(code));
            try
            {
                if (System.Threading.Thread.CurrentThread.GetApartmentState() != System.Threading.ApartmentState.STA)
                    throw new InvalidOperationException("ETABS must open this WPF plugin on its STA UI thread.");
                var window = new FluentMainWindow();
                window.SetHostCompletion(completion);
                cPluginCallback noAdditionalCallback = null!;
                window.SetSapModel(ref sapModel, ref noAdditionalCallback);
                window.Show();
            }
            catch (Exception ex)
            {
                completion.Complete(1);
                try { System.Windows.MessageBox.Show("Plugin startup error:\n" + ex.Message, "OptiStruct Loads Designer", MessageBoxButton.OK, MessageBoxImage.Error); }
                catch { }
            }
        }
    }
}
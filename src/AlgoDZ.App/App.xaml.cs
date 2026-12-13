using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace AlgoDZ.App
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            // Ensure smooth rendering even on older Windows 7 school lab GPUs
            try
            {
                if (RenderCapability.Tier >> 16 == 0)
                {
                    RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
                }
            }
            catch
            {
                // Ignore if unavailable
            }

            base.OnStartup(e);
        }
    }
}

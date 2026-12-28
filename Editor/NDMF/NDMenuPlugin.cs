using nadena.dev.ndmf;
using Custom.NDMenuManager.Editor.NDMF;

[assembly: ExportsPlugin(typeof(NDMenuPlugin))]

namespace Custom.NDMenuManager.Editor.NDMF
{
    public class NDMenuPlugin : Plugin<NDMenuPlugin>
    {
        public override string QualifiedName => "pseny7.vrc.nd-menu-manager";
        public override string DisplayName => "psenY7 ND Menu Manager";

        protected override void Configure()
        {
            InPhase(BuildPhase.Generating)
                .Run("Generate ND Menus & FX Layers", ctx =>
                {
                    NDMenuBuildPass.Execute(ctx);
                });

            // Read-only reporting & validation pass after Modular Avatar and other Transforming plugins run.
            InPhase(BuildPhase.Optimizing)
                .Run("Report ND Menu result", ctx =>
                {
                    NDMenuReportPass.Execute(ctx);
                });
        }
    }
}

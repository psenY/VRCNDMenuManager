using UnityEditor;

namespace Custom.NDMenuManager.Editor.UI
{
    /// <summary>
    /// Opens the integrated Quick Wizard tab inside MenuManagerWindow.
    /// </summary>
    public static class MenuGeneratorWizard
    {
        [MenuItem("Tools/psenY7 ND Menu Manager Wizard", priority = 101)]
        public static void OpenWizard()
        {
            MenuManagerWindow.OpenWizardView();
        }
    }
}

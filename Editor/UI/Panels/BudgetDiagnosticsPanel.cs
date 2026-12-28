using System;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;

namespace Custom.NDMenuManager.Editor.UI.Panels
{
    public enum BudgetFilterCategory
    {
        All,
        SyncedOnly,
        LocalOnly,
        BaseOnly,
        NDMenuOnly,
        OptimizableOnly
    }

    /// <summary>
    /// Reusable Expression Parameter bit-budget dashboard and diagnostics table embedded in both
    /// MenuManagerWindow and the standalone NDParameterInspectorWindow.
    /// </summary>
    public sealed class BudgetDiagnosticsPanel
    {
        private readonly VisualElement _root;
        private readonly bool _showStandaloneButton;

        private Label _totalBitsBadge;
        private Label _remainingBitsBadge;
        private Label _baseBitsBadge;
        private Label _addedBitsBadge;
        private Label _localBadge;
        private VisualElement _progressBarFill;
        private Label _progressText;
        private ScrollView _tableScrollView;

        private BudgetFilterCategory _currentFilter = BudgetFilterCategory.All;
        private string _searchKeyword = "";
        private BitBudgetResult _currentResult;
        private VRCAvatarDescriptor _currentAvatar;

        public BudgetDiagnosticsPanel(VisualElement root, bool showStandaloneButton)
        {
            _root = root;
            _showStandaloneButton = showStandaloneButton;
            BuildLayout();
        }

        public void Render(VRCAvatarDescriptor avatar)
        {
            _currentAvatar = avatar;
            _currentResult = BitBudgetCalculator.Calculate(avatar);

            int max = _currentResult.maxBits > 0 ? _currentResult.maxBits : BitBudgetCalculator.MaxBits;
            int remain = Mathf.Max(0, max - _currentResult.totalUsedBits);

            if (_totalBitsBadge != null) _totalBitsBadge.text = $"{_currentResult.totalUsedBits} / {max} bits";
            if (_remainingBitsBadge != null)
            {
                _remainingBitsBadge.text = $"{remain} bits";
                _remainingBitsBadge.style.color = _currentResult.isExceeded
                    ? new Color(0.95f, 0.3f, 0.3f)
                    : new Color(0.38f, 0.75f, 0.98f);
            }
            if (_baseBitsBadge != null) _baseBitsBadge.text = $"{_currentResult.baseBits} bits";
            if (_addedBitsBadge != null) _addedBitsBadge.text = $"{_currentResult.addedBits} bits";
            if (_localBadge != null) _localBadge.text = $"{_currentResult.localOnlyCount} params (0b)";

            if (_progressBarFill != null)
            {
                _progressBarFill.style.width = Length.Percent(_currentResult.percentage * 100f);
                _progressBarFill.style.backgroundColor = _currentResult.barColor;
            }
            if (_progressText != null)
            {
                _progressText.text = avatar == null
                    ? "Select a target Avatar above"
                    : _currentResult.statusText;
            }

            RenderTable();
        }

        public string BuildMarkdownReport()
        {
            var sb = new StringBuilder();
            int max = _currentResult.maxBits > 0 ? _currentResult.maxBits : BitBudgetCalculator.MaxBits;
            sb.AppendLine("# Avatar Expression Parameters Budget Report");
            sb.AppendLine($"- Avatar: {(_currentAvatar != null ? _currentAvatar.gameObject.name : "Unknown")}");
            sb.AppendLine($"- Synced Used: {_currentResult.totalUsedBits} / {max} bits ({_currentResult.percentage:P1})");
            sb.AppendLine($"- Base: {_currentResult.baseBits} bits | ND Added: {_currentResult.addedBits} bits | Remaining: {max - _currentResult.totalUsedBits} bits | Local Only: {_currentResult.localOnlyCount}");
            if (_currentResult.totalBitsSavedByPacking > 0)
                sb.AppendLine($"- Saved via Int-Packing: {_currentResult.totalBitsSavedByPacking} bits");
            sb.AppendLine();
            sb.AppendLine("| Type | Parameter | Sync | Saved | Default | Source | Notes |");
            sb.AppendLine("| :--- | :--- | :--- | :--- | :--- | :--- | :--- |");

            if (_currentResult.parameters != null)
            {
                foreach (var p in _currentResult.parameters)
                {
                    string sync = p.IsSynced ? "Synced" : "Local";
                    string save = p.IsSaved ? "Yes" : "No";
                    string note = p.IsOptimizable ? p.OptimizationTip : (p.BitsSavedByIntPacking > 0 ? $"Saved {p.BitsSavedByIntPacking}b" : "-");
                    sb.AppendLine($"| {p.ValueType} ({p.BitCost}b) | `{p.Name}` | {sync} | {save} | {p.DefaultValue} | {p.Category} - {p.SourcePath} | {note} |");
                }
            }

            return sb.ToString();
        }

        private void BuildLayout()
        {
            _root.Clear();

            var dashboardCard = new VisualElement
            {
                style =
                {
                    backgroundColor = new Color(0.12f, 0.13f, 0.20f),
                    borderTopLeftRadius = 8, borderTopRightRadius = 8,
                    borderBottomLeftRadius = 8, borderBottomRightRadius = 8,
                    borderTopWidth = 1, borderBottomWidth = 1, borderLeftWidth = 1, borderRightWidth = 1,
                    borderTopColor = new Color(0.22f, 0.25f, 0.38f),
                    borderBottomColor = new Color(0.22f, 0.25f, 0.38f),
                    borderLeftColor = new Color(0.22f, 0.25f, 0.38f),
                    borderRightColor = new Color(0.22f, 0.25f, 0.38f),
                    paddingLeft = 14, paddingRight = 14, paddingTop = 12, paddingBottom = 12,
                    marginBottom = 12
                }
            };

            var statRow = new VisualElement
            {
                style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, marginBottom = 10 }
            };

            _totalBitsBadge = CreateStatBadge(statRow, "Synced Used", "0 / 256 bits", new Color(0.24f, 0.70f, 0.44f));
            _remainingBitsBadge = CreateStatBadge(statRow, "Remaining", "256 bits", new Color(0.38f, 0.75f, 0.98f));
            _baseBitsBadge = CreateStatBadge(statRow, "Base Params", "0 bits", new Color(0.6f, 0.65f, 0.8f));
            _addedBitsBadge = CreateStatBadge(statRow, "ND Added", "0 bits", new Color(0.75f, 0.55f, 0.95f));
            _localBadge = CreateStatBadge(statRow, "Local Only", "0 params (0b)", new Color(0.6f, 0.65f, 0.75f));
            dashboardCard.Add(statRow);

            var progressBg = new VisualElement
            {
                style =
                {
                    height = 14, backgroundColor = new Color(0.08f, 0.09f, 0.14f),
                    borderTopLeftRadius = 7, borderTopRightRadius = 7,
                    borderBottomLeftRadius = 7, borderBottomRightRadius = 7,
                    overflow = Overflow.Hidden, marginBottom = 6
                }
            };

            _progressBarFill = new VisualElement
            {
                style = { height = Length.Percent(100), width = Length.Percent(0), backgroundColor = new Color(0.24f, 0.70f, 0.44f) }
            };
            progressBg.Add(_progressBarFill);
            dashboardCard.Add(progressBg);

            _progressText = new Label("Select a target Avatar") { style = { fontSize = 11.5f, color = new Color(0.7f, 0.75f, 0.85f) } };
            dashboardCard.Add(_progressText);
            _root.Add(dashboardCard);

            var filterRow = new VisualElement
            {
                style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 10 }
            };

            var searchField = new TextField("Search:") { value = _searchKeyword, style = { width = 240 } };
            searchField.RegisterValueChangedCallback(evt =>
            {
                _searchKeyword = evt.newValue?.Trim().ToLowerInvariant() ?? "";
                RenderTable();
            });
            filterRow.Add(searchField);

            var filterBtns = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            AddFilterButton(filterBtns, "All", BudgetFilterCategory.All);
            AddFilterButton(filterBtns, "Synced", BudgetFilterCategory.SyncedOnly);
            AddFilterButton(filterBtns, "Local", BudgetFilterCategory.LocalOnly);
            AddFilterButton(filterBtns, "Base", BudgetFilterCategory.BaseOnly);
            AddFilterButton(filterBtns, "ND Menu", BudgetFilterCategory.NDMenuOnly);
            AddFilterButton(filterBtns, "Diagnostics", BudgetFilterCategory.OptimizableOnly);

            var copyBtn = new Button(() =>
            {
                if (_currentResult.parameters == null || _currentResult.parameters.Count == 0)
                {
                    EditorUtility.DisplayDialog("Report", "No parameter data available to export.", "OK");
                    return;
                }
                GUIUtility.systemCopyBuffer = BuildMarkdownReport();
                EditorUtility.DisplayDialog("Copied", "Markdown budget report copied to clipboard.", "OK");
            }) { text = "Copy Markdown" };
            copyBtn.style.height = 24;
            copyBtn.style.marginLeft = 8;
            filterBtns.Add(copyBtn);

            if (_showStandaloneButton)
            {
                var popoutBtn = new Button(() => NDParameterInspectorWindow.Open(_currentAvatar)) { text = "Pop Out" };
                popoutBtn.style.height = 24;
                popoutBtn.style.marginLeft = 4;
                filterBtns.Add(popoutBtn);
            }

            filterRow.Add(filterBtns);
            _root.Add(filterRow);

            var tableCard = new VisualElement
            {
                style =
                {
                    flexGrow = 1,
                    backgroundColor = new Color(0.10f, 0.11f, 0.17f),
                    borderTopLeftRadius = 6, borderTopRightRadius = 6,
                    borderBottomLeftRadius = 6, borderBottomRightRadius = 6,
                    borderTopWidth = 1, borderBottomWidth = 1, borderLeftWidth = 1, borderRightWidth = 1,
                    borderTopColor = new Color(0.20f, 0.22f, 0.34f),
                    borderBottomColor = new Color(0.20f, 0.22f, 0.34f),
                    borderLeftColor = new Color(0.20f, 0.22f, 0.34f),
                    borderRightColor = new Color(0.20f, 0.22f, 0.34f),
                    overflow = Overflow.Hidden
                }
            };

            var tableHeader = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row, alignItems = Align.Center,
                    backgroundColor = new Color(0.14f, 0.16f, 0.24f), height = 32,
                    paddingLeft = 10, paddingRight = 10,
                    borderBottomWidth = 1, borderBottomColor = new Color(0.22f, 0.25f, 0.38f)
                }
            };

            AddHeaderCol(tableHeader, "Type / Cost", 105);
            AddHeaderCol(tableHeader, "Parameter Name", 200);
            AddHeaderCol(tableHeader, "Sync", 75);
            AddHeaderCol(tableHeader, "Saved", 60);
            AddHeaderCol(tableHeader, "Default", 65);
            AddHeaderCol(tableHeader, "Source", 220);
            AddHeaderCol(tableHeader, "Actions / Notes", 160);
            tableCard.Add(tableHeader);

            _tableScrollView = new ScrollView { style = { flexGrow = 1 } };
            tableCard.Add(_tableScrollView);
            _root.Add(tableCard);
        }

        private void RenderTable()
        {
            if (_tableScrollView == null) return;
            _tableScrollView.Clear();

            if (_currentResult.parameters == null || _currentResult.parameters.Count == 0)
            {
                _tableScrollView.Add(new Label(_currentAvatar == null ? "Select a target Avatar first." : "No expression parameters found.")
                {
                    style = { paddingTop = 40, unityTextAlign = TextAnchor.MiddleCenter, color = new Color(0.5f, 0.55f, 0.65f) }
                });
                return;
            }

            var list = _currentResult.parameters.AsEnumerable();
            switch (_currentFilter)
            {
                case BudgetFilterCategory.SyncedOnly: list = list.Where(p => p.IsSynced); break;
                case BudgetFilterCategory.LocalOnly: list = list.Where(p => !p.IsSynced); break;
                case BudgetFilterCategory.BaseOnly: list = list.Where(p => p.Category.Contains("Avatar Base")); break;
                case BudgetFilterCategory.NDMenuOnly: list = list.Where(p => p.Category.Contains("ND Menu")); break;
                case BudgetFilterCategory.OptimizableOnly: list = list.Where(p => p.IsOptimizable); break;
            }

            if (!string.IsNullOrEmpty(_searchKeyword))
            {
                list = list.Where(p =>
                    (p.Name != null && p.Name.ToLowerInvariant().Contains(_searchKeyword)) ||
                    (p.SourcePath != null && p.SourcePath.ToLowerInvariant().Contains(_searchKeyword)) ||
                    (p.Category != null && p.Category.ToLowerInvariant().Contains(_searchKeyword)));
            }

            int index = 0;
            foreach (var p in list)
            {
                var row = new VisualElement
                {
                    style =
                    {
                        flexDirection = FlexDirection.Row, alignItems = Align.Center,
                        minHeight = 32, paddingLeft = 10, paddingRight = 10,
                        backgroundColor = (index % 2 == 0) ? new Color(0.10f, 0.11f, 0.17f) : new Color(0.12f, 0.13f, 0.20f),
                        borderBottomWidth = 1, borderBottomColor = new Color(0.16f, 0.18f, 0.27f)
                    }
                };

                var col1 = new VisualElement { style = { width = 105, flexDirection = FlexDirection.Row, alignItems = Align.Center } };
                var badge = new Label
                {
                    style =
                    {
                        fontSize = 11, unityFontStyleAndWeight = FontStyle.Bold,
                        paddingLeft = 6, paddingRight = 6, paddingTop = 2, paddingBottom = 2,
                        borderTopLeftRadius = 4, borderTopRightRadius = 4,
                        borderBottomLeftRadius = 4, borderBottomRightRadius = 4
                    }
                };

                if (!p.IsSynced)
                {
                    badge.text = "0b Local";
                    badge.style.backgroundColor = new Color(0.2f, 0.22f, 0.28f);
                    badge.style.color = new Color(0.6f, 0.65f, 0.75f);
                }
                else if (p.ValueType == "Bool")
                {
                    badge.text = "1b Bool";
                    badge.style.backgroundColor = new Color(0.12f, 0.32f, 0.55f);
                    badge.style.color = new Color(0.4f, 0.85f, 1.0f);
                }
                else if (p.ValueType == "Int")
                {
                    badge.text = "8b Int";
                    badge.style.backgroundColor = new Color(0.35f, 0.15f, 0.55f);
                    badge.style.color = new Color(0.85f, 0.6f, 1.0f);
                }
                else
                {
                    badge.text = "8b Float";
                    badge.style.backgroundColor = new Color(0.55f, 0.3f, 0.1f);
                    badge.style.color = new Color(1.0f, 0.75f, 0.4f);
                }
                col1.Add(badge);
                row.Add(col1);

                row.Add(new Label(p.Name) { style = { width = 200, fontSize = 12, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.9f, 0.93f, 0.98f) } });
                row.Add(new Label(p.IsSynced ? "Synced" : "Local") { style = { width = 75, fontSize = 11, color = p.IsSynced ? new Color(0.35f, 0.85f, 0.55f) : new Color(0.5f, 0.55f, 0.65f) } });
                row.Add(new Label(p.IsSaved ? "Yes" : "No") { style = { width = 60, fontSize = 11, color = p.IsSaved ? new Color(0.7f, 0.75f, 0.9f) : new Color(0.5f, 0.55f, 0.65f) } });
                row.Add(new Label(p.DefaultValue) { style = { width = 65, fontSize = 11, color = new Color(0.85f, 0.88f, 0.95f) } });

                var col6 = new VisualElement { style = { width = 220, flexDirection = FlexDirection.Column, justifyContent = Justify.Center } };
                col6.Add(new Label(p.Category) { style = { fontSize = 10, color = new Color(0.5f, 0.55f, 0.7f), marginBottom = 1 } });
                col6.Add(new Label(p.SourcePath) { style = { fontSize = 11, color = new Color(0.75f, 0.8f, 0.9f) } });
                row.Add(col6);

                var col7 = new VisualElement { style = { width = 160, flexDirection = FlexDirection.Row, alignItems = Align.Center } };
                var targetObj = p.SourceComponent ?? (UnityEngine.Object)p.SourceGameObject;
                if (targetObj != null)
                {
                    var pingBtn = new Button(() =>
                    {
                        EditorGUIUtility.PingObject(targetObj);
                        if (p.SourceGameObject != null) Selection.activeGameObject = p.SourceGameObject;
                    }) { text = "Ping", style = { height = 20, fontSize = 10, marginRight = 4 } };
                    col7.Add(pingBtn);
                }
                if (p.SourceGameObject != null)
                {
                    var prevBtn = new Button(() => NDItemPreviewWindow.ShowPreview(p.SourceGameObject))
                    {
                        text = "3D",
                        style = { height = 20, fontSize = 10, marginRight = 4 }
                    };
                    col7.Add(prevBtn);
                }
                if (p.IsOptimizable)
                {
                    col7.Add(new Label(p.HasTypeConflict ? "Conflict" : "Tip")
                    {
                        tooltip = p.OptimizationTip,
                        style =
                        {
                            fontSize = 10,
                            backgroundColor = p.HasTypeConflict ? new Color(0.6f, 0.15f, 0.15f) : new Color(0.55f, 0.4f, 0.05f),
                            color = Color.white,
                            paddingLeft = 4, paddingRight = 4,
                            borderTopLeftRadius = 3, borderTopRightRadius = 3,
                            borderBottomLeftRadius = 3, borderBottomRightRadius = 3
                        }
                    });
                }
                else if (p.BitsSavedByIntPacking > 0)
                {
                    col7.Add(new Label($"-{p.BitsSavedByIntPacking}b")
                    {
                        tooltip = $"Int-packing {p.IntGroupOptionCount} states saves {p.BitsSavedByIntPacking} bits vs Bools",
                        style =
                        {
                            fontSize = 10, backgroundColor = new Color(0.1f, 0.45f, 0.25f), color = Color.white,
                            paddingLeft = 4, paddingRight = 4,
                            borderTopLeftRadius = 3, borderTopRightRadius = 3,
                            borderBottomLeftRadius = 3, borderBottomRightRadius = 3
                        }
                    });
                }
                row.Add(col7);

                _tableScrollView.Add(row);
                index++;
            }
        }

        private static Label CreateStatBadge(VisualElement parent, string title, string val, Color valColor)
        {
            var box = new VisualElement { style = { alignItems = Align.Center } };
            box.Add(new Label(title) { style = { fontSize = 11, color = new Color(0.55f, 0.6f, 0.72f), marginBottom = 2 } });
            var vLbl = new Label(val) { style = { fontSize = 14, unityFontStyleAndWeight = FontStyle.Bold, color = valColor } };
            box.Add(vLbl);
            parent.Add(box);
            return vLbl;
        }

        private void AddFilterButton(VisualElement parent, string text, BudgetFilterCategory cat)
        {
            var btn = new Button(() =>
            {
                _currentFilter = cat;
                RenderTable();
            }) { text = text, style = { height = 24, fontSize = 11, marginLeft = 3 } };
            parent.Add(btn);
        }

        private static void AddHeaderCol(VisualElement parent, string text, float width)
        {
            parent.Add(new Label(text)
            {
                style = { width = width, fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.65f, 0.7f, 0.85f) }
            });
        }
    }
}

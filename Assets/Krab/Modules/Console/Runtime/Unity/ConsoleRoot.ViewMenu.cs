using Krab.Console.Unity.Controls;
using UnityEngine.UIElements;

namespace Krab.Console.Unity
{
    public sealed partial class ConsoleRoot
    {
        private VisualElement _viewMenu;

        private void ToggleViewMenu()
        {
            if (_viewMenu != null)
            {
                CloseViewMenu();
                return;
            }

            _viewMenu = new VisualElement();
            _viewMenu.AddToClassList("kc-menu");
            foreach (var panel in _panels)
            {
                var visible = _dock.Layout.Contains(panel.Id);
                var id = panel.Id;
                _viewMenu.Add(CreateMenuItem(visible ? "✓" : string.Empty, panel.Title, () =>
                {
                    if (visible) HidePanel(id);
                    else ShowPanel(id);
                }));
            }

            var separator = new VisualElement();
            separator.AddToClassList("kc-menu__separator");
            _viewMenu.Add(separator);
            _viewMenu.Add(CreateMenuItem(ConsoleReorder.Editing ? "✓" : string.Empty,
                "並べ替え・入れ替え（ドラッグで項目・カードを動かす、MIDIの割り当てを入れ替える）", () =>
                {
                    ConsoleReorder.SetEditing(!ConsoleReorder.Editing);
                    CloseViewMenu();
                }));
            _viewMenu.Add(CreateMenuItem(string.Empty, "Reset layout", ResetLayout));
            if (_presets.Count > 0)
                _viewMenu.Add(CreateMenuItem(string.Empty, "保存した配置を消す（今のプリセット）", ForgetSavedPreset));

            var anchor = _overlay.WorldToLocal(_viewButton.worldBound.position);
            _viewMenu.style.top = anchor.y + _viewButton.worldBound.height + 4;
            _viewMenu.style.right = _overlay.layout.width - anchor.x - _viewButton.worldBound.width;
            _overlay.Add(_viewMenu);
        }

        private void CloseViewMenu()
        {
            _viewMenu?.RemoveFromHierarchy();
            _viewMenu = null;
        }

        private void OnShellPointerDown(PointerDownEvent evt)
        {
            if (_viewMenu == null || evt.target is not VisualElement target) return;
            if (_viewMenu.Contains(target) || _viewButton.Contains(target)) return;

            CloseViewMenu();
        }

        private static VisualElement CreateMenuItem(string check, string text, System.Action onClick)
        {
            var item = new VisualElement();
            item.AddToClassList("kc-menu__item");
            item.Add(ConsoleUi.Label(check, "kc-menu__check"));
            item.Add(ConsoleUi.Label(text));
            item.RegisterCallback<ClickEvent>(_ => onClick());
            return item;
        }
    }
}

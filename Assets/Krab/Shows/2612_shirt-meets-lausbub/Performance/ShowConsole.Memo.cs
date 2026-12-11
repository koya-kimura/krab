using Krab.Console.Unity;
using PrefsGUI;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.Performance
{
    // A plain note to type into (the running order, things to remember), kept with the settings by Save.
    public sealed partial class ShowConsole
    {
        private readonly PrefsString _memo = new("Show Memo", "");

        private void RegisterMemo()
        {
            _console.Register(new ConsolePanel("memo", "メモ", CreateMemo, "✎"));
        }

        private VisualElement CreateMemo()
        {
            var field = new TextField { multiline = true, value = _memo.Get() };
            field.style.flexGrow = 1f;
            field.style.whiteSpace = WhiteSpace.Normal;
            field.RegisterValueChangedCallback(evt => _memo.Set(evt.newValue));
            return field;
        }
    }
}

using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Controls
{
    /// <summary>Swaps a label for a text field in place. Enter or leaving the field commits, Escape cancels.</summary>
    public static class InlineEdit
    {
        public const string EditorClass = "kc-inline-edit";

        public static bool IsEditing(Label label) => label.style.display == DisplayStyle.None;

        public static void Begin(Label label, string text, Action<string> commit)
        {
            if (label.parent == null || IsEditing(label)) return;

            var editor = new TextField { value = text ?? string.Empty };
            editor.AddToClassList(EditorClass);
            var finished = false;

            void Finish(bool apply)
            {
                if (finished) return;

                finished = true;
                if (apply) commit?.Invoke(editor.value);
                // Removing the field inside its own focus or key event confuses the focus controller; wait a frame.
                editor.schedule.Execute(() =>
                {
                    editor.RemoveFromHierarchy();
                    label.style.display = StyleKeyword.Null;
                });
            }

            editor.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode is KeyCode.Return or KeyCode.KeypadEnter) Finish(true);
                else if (evt.keyCode == KeyCode.Escape) Finish(false);
            }, TrickleDown.TrickleDown);
            editor.RegisterCallback<FocusOutEvent>(_ => Finish(true));
            editor.RegisterCallback<PointerDownEvent>(evt => evt.StopPropagation());

            label.style.display = DisplayStyle.None;
            label.parent.Insert(label.parent.IndexOf(label), editor);
            editor.schedule.Execute(() => editor.Focus());
        }
    }
}

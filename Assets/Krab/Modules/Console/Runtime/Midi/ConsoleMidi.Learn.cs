using System.Linq;
using Krab.Common.Midi.Core;
using Krab.Console.Core.Parameters;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
using UnityEngine.UIElements;

namespace Krab.Console.Midi
{
    // Learn runs from the controller to the screen: pick a pad or knob, then click the UI it should play.
    public sealed partial class ConsoleMidi
    {
        private const string LearningClass = "kc-learning";
        private const string LearningTriggerClass = "kc-learning--trigger";
        private const string LearningParameterClass = "kc-learning--parameter";

        private VisualElement _learnRoot;
        private VisualElement _banner;
        private Label _bannerText;
        private bool _swallowClick;

        private bool _appending;

        /// <summary>The pad or knob waiting for a UI element, while learning.</summary>
        public MidiControl? LearningControl { get; private set; }

        /// <summary>
        /// Waits for the next click on a marked element (ConsoleBind) and binds the control to it. With append (pads
        /// only) the element is added after what the pad plays, so it plays them in turn (AppendToChain).
        /// </summary>
        public void BeginLearn(MidiControl control, bool append = false)
        {
            if (_bindings == null || _learnRoot == null) return;

            LearningControl = control;
            _appending = append && control.Type == MidiMessageType.Note;
            var pad = control.Type == MidiMessageType.Note;
            Shell()?.EnableInClassList(LearningTriggerClass, pad);
            Shell()?.EnableInClassList(LearningParameterClass, !pad);
            ShowBanner(_appending
                ? $"{Describe(control)} で続けて切り替えるボタン・カードを押す（押すごとに順に変わる）"
                : pad
                ? $"{Describe(control)} に割り当てるボタン・カードを押す"
                : $"{Describe(control)} に割り当てるつまみ・フェーダーを押す");
            Changed?.Invoke();
        }

        public void CancelLearn()
        {
            if (!LearningControl.HasValue) return;

            LearningControl = null;
            _appending = false;
            _banner?.RemoveFromHierarchy();
            var shell = Shell();
            shell?.RemoveFromClassList(LearningClass);
            shell?.RemoveFromClassList(LearningTriggerClass);
            shell?.RemoveFromClassList(LearningParameterClass);
            Changed?.Invoke();
        }

        /// <summary>Clears whatever is on the control.</summary>
        public void Unbind(MidiControl control)
        {
            var action = Find(control);
            if (action != null) Unbind(action, control.Device);
        }

        private void ListenForLearn()
        {
            var document = _console ? _console.GetComponent<UIDocument>() : null;
            _learnRoot = document ? document.rootVisualElement : null;
            if (_learnRoot == null) return;

            _learnRoot.RegisterCallback<PointerDownEvent>(OnLearnPointerDown, TrickleDown.TrickleDown);
            _learnRoot.RegisterCallback<PointerUpEvent>(OnLearnPointerUp, TrickleDown.TrickleDown);
            _learnRoot.RegisterCallback<ClickEvent>(OnLearnClick, TrickleDown.TrickleDown);
        }

        private void StopListeningForLearn()
        {
            if (_learnRoot == null) return;

            _learnRoot.UnregisterCallback<PointerDownEvent>(OnLearnPointerDown, TrickleDown.TrickleDown);
            _learnRoot.UnregisterCallback<PointerUpEvent>(OnLearnPointerUp, TrickleDown.TrickleDown);
            _learnRoot.UnregisterCallback<ClickEvent>(OnLearnClick, TrickleDown.TrickleDown);
        }

        private void OnLearnPointerDown(PointerDownEvent evt)
        {
            _swallowClick = false;
            if (LearningControl is not { } control || evt.target is not VisualElement target) return;
            if (_banner != null && _banner.Contains(target)) return;

            // While learning, a press only chooses; nothing under it runs.
            evt.StopImmediatePropagation();
            _swallowClick = true;
            if (evt.button == 1)
            {
                CancelLearn();
                return;
            }

            if (!ConsoleBind.TryFind(target, out var marked, out var triggerId, out var parameter))
            {
                SetBannerText("ここは割り当てられない。光っている部品を押す（右クリックで取り消し）");
                return;
            }

            var action = ResolveLearnTarget(control, triggerId, parameter, out var problem);
            if (action == null)
            {
                SetBannerText(problem);
                return;
            }

            RememberPlace(action.Id, marked);
            if (_appending)
            {
                if (!AppendToChain(control, action, out problem))
                {
                    SetBannerText(problem ?? "続けて覚えられない");
                    return;
                }

                if (_console) _console.Log.Add("midi", $"{Describe(control)} ＋ {action.Label}");
                CancelLearn();
                return;
            }

            _bindings.Bind(action.Id, control);
            if (_console) _console.Log.Add("midi", $"{Describe(control)} ← {action.Label}");
            CancelLearn();
        }

        private void OnLearnPointerUp(PointerUpEvent evt)
        {
            if (_swallowClick) evt.StopImmediatePropagation();
        }

        private void OnLearnClick(ClickEvent evt)
        {
            if (!_swallowClick) return;

            evt.StopImmediatePropagation();
            _swallowClick = false;
        }

        private ConsoleMidiAction ResolveLearnTarget(MidiControl control, string triggerId, ConsoleParameter parameter,
            out string problem)
        {
            problem = null;
            if (control.Type == MidiMessageType.Note)
            {
                var trigger = triggerId == null
                    ? null
                    : _actions.FirstOrDefault(action => action.IsTrigger && !action.IsExternal && action.Id == _idPrefix + triggerId) ??
                      _actions.FirstOrDefault(action => action.IsExternal && action.Id == triggerId);
                if (trigger == null)
                {
                    problem = triggerId == null
                        ? "パッドにはボタン・カードを選ぶ（つまみはつまみへ）"
                        : $"「{triggerId}」はMIDIに登録されていない（ConsoleMidi.RegisterTrigger）";
                }

                return trigger;
            }

            if (parameter == null)
            {
                problem = "つまみにはつまみ・フェーダーを選ぶ";
                return null;
            }

            // Any knob or fader on screen can be learned; parameters not registered yet are registered here.
            return _actions.FirstOrDefault(action => action.Parameter == parameter) ?? RegisterParameter(parameter);
        }

        private void ShowBanner(string text)
        {
            var shell = Shell();
            if (shell == null) return;

            if (_banner == null)
            {
                _bannerText = ConsoleUi.Label(string.Empty, "kc-learn-banner__text");
                _banner = ConsoleUi.Group(ConsoleUi.Label("LEARN", "kc-learn-banner__tag"), _bannerText,
                    ConsoleUi.Button("取り消し", CancelLearn, "kc-button--small"));
                _banner.AddToClassList("kc-learn-banner");
            }

            SetBannerText(text);
            shell.AddToClassList(LearningClass);
            shell.Add(_banner);
        }

        private void SetBannerText(string text)
        {
            if (_bannerText != null) _bannerText.text = text;
        }

        private VisualElement Shell() => _learnRoot?.Q(className: "kc-root");
    }
}

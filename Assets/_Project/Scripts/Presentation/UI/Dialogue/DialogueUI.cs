using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using CultivationGame.Core;
using CultivationGame.Data;

namespace CultivationGame.UI
{
    public class DialogueUI : MonoBehaviour
    {
        private const string PanelId = "Dialogue";
        private const int MaxChoices = 4;

        [Header("Settings")]
        [SerializeField] private float typewriterSpeed = 0.03f;

        private VisualElement _dialoguePanel;
        private VisualElement _portraitImage;
        private Label _nameLabel;
        private Label _textLabel;
        private VisualElement _choicesContainer;

        private DialogueNode _currentNode;
        private NPCData _currentNPC;
        private Coroutine _typewriterCoroutine;
        private bool _isTyping;
        private string _fullText;
        private int _openedFrame;

        public void InitializeUI(VisualElement root)
        {
            // Keep the panel inside its UXML template, which owns Dialogue.uss.
            _dialoguePanel = root.Q<VisualElement>("DialogueOverlay");
            if (_dialoguePanel != null)
            {
                _portraitImage = _dialoguePanel.Q<VisualElement>("DialoguePortrait");
                _nameLabel = _dialoguePanel.Q<Label>("DialogueSpeakerName");
                _textLabel = _dialoguePanel.Q<Label>("DialogueText");
                _choicesContainer = _dialoguePanel.Q<VisualElement>("DialogueChoices");
                _dialoguePanel.Q<VisualElement>("DialoguePanel")?.AddToClassList("panel-card");
            }
            else BuildUI(root);
            Hide();

            EventBus<DialogueRequestedEvent>.Unsubscribe(ReceiveDialogueRequested);
            EventBus<DialogueRequestedEvent>.Subscribe(ReceiveDialogueRequested);
            EventBus<PanelStateChangedEvent>.Unsubscribe(ReceivePanelStateChanged);
            EventBus<PanelStateChangedEvent>.Subscribe(ReceivePanelStateChanged);
        }

        private void OnDisable()
        {
            EventBus<DialogueRequestedEvent>.Unsubscribe(ReceiveDialogueRequested);
            EventBus<PanelStateChangedEvent>.Unsubscribe(ReceivePanelStateChanged);
            ResetDialogue();
        }

        private void ReceivePanelStateChanged(PanelStateChangedEvent value) => HandlePanelStateChanged(value.PanelId, value.IsOpen);

        private void HandlePanelStateChanged(string panelId, bool open)
        {
            if (panelId == PanelId && !open) ResetDialogue();
        }

        private void ReceiveDialogueRequested(DialogueRequestedEvent value) => HandleDialogueRequested(value.Npc);

        private void HandleDialogueRequested(NPCData npc)
        {
            if (npc == null) return;
            StartDialogue(npc, npc.startNode);
        }

        private void Update()
        {
            if (_dialoguePanel == null || _dialoguePanel.style.display == DisplayStyle.None)
                return;
            if (Time.frameCount <= _openedFrame) return;

            var kb = Keyboard.current;
            if (kb == null) return;

            if (!_isTyping && _currentNode?.choices != null)
            {
                int choice = kb.digit1Key.wasPressedThisFrame ? 0 : kb.digit2Key.wasPressedThisFrame ? 1 :
                    kb.digit3Key.wasPressedThisFrame ? 2 : kb.digit4Key.wasPressedThisFrame ? 3 : -1;
                if (choice >= 0 && choice < _currentNode.choices.Length)
                {
                    OnChoiceSelected(_currentNode.choices[choice].nextNode);
                    return;
                }
            }
            if (kb.spaceKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame)
            {
                if (_isTyping)
                {
                    SkipTypewriter();
                }
                else if (_currentNode != null &&
                         (_currentNode.choices == null || _currentNode.choices.Length == 0))
                {
                    EndDialogue();
                }
            }
        }

        /// <summary>
        /// Call to open the dialogue panel with a specific NPC and starting node.
        /// </summary>
        public void StartDialogue(NPCData npcData, DialogueNode startNode)
        {
            if (npcData == null || startNode == null) return;

            _currentNPC = npcData;
            _openedFrame = Time.frameCount;
            Show();
            GameStateManager.Instance?.OpenPanel(PanelId);
            DialogueStateChangedEvent.Publish(true);
            ShowNode(startNode);
        }

        private void ShowNode(DialogueNode node)
        {
            _currentNode = node;

            if (node == null)
            {
                EndDialogue();
                return;
            }

            // Portrait
            if (_portraitImage != null)
            {
                if (_currentNPC != null && _currentNPC.portrait != null)
                {
                    _portraitImage.style.backgroundImage = new StyleBackground(_currentNPC.portrait);
                    _portraitImage.style.display = DisplayStyle.Flex;
                }
                else
                {
                    _portraitImage.style.display = DisplayStyle.None;
                }
            }

            // NPC name
            if (_nameLabel != null)
                _nameLabel.text = _currentNPC != null ? _currentNPC.npcName : string.Empty;

            // Start typewriter
            _fullText = node.dialogueText ?? string.Empty;
            if (node.offersValleyOath)
            {
                if (ValleyJourney.TakeOath())
                    NotificationEvent.Publish("Oath of the Five   /   +25% cultivation from meditation", NotificationKind.Success);
                else _fullText = ValleyJourney.State.oath ? node.completedText : node.waitingText;
            }
            if (_typewriterCoroutine != null)
                StopCoroutine(_typewriterCoroutine);
            _typewriterCoroutine = StartCoroutine(TypewriterRoutine());
        }

        private IEnumerator TypewriterRoutine()
        {
            _isTyping = true;
            _textLabel.text = string.Empty;
            _choicesContainer.style.display = DisplayStyle.None;

            float elapsed = 0;
            int shown = 0;
            while (shown < _fullText.Length && typewriterSpeed > 0)
            {
                elapsed += Time.unscaledDeltaTime;
                int next = Mathf.Min(_fullText.Length, 1 + (int)(elapsed / typewriterSpeed));
                if (next != shown) _textLabel.text = _fullText.Substring(0, next);
                shown = next;
                yield return null;
            }
            _textLabel.text = _fullText;

            _isTyping = false;
            ShowChoices();
        }

        private void SkipTypewriter()
        {
            if (_typewriterCoroutine != null)
                StopCoroutine(_typewriterCoroutine);

            _textLabel.text = _fullText;
            _isTyping = false;
            ShowChoices();
        }

        private void ShowChoices()
        {
            _choicesContainer.Clear();

            if (_currentNode == null || _currentNode.choices == null ||
                _currentNode.choices.Length == 0)
            {
                // No choices — pressing Space/E will close
                _choicesContainer.style.display = DisplayStyle.None;
                return;
            }

            int count = Mathf.Min(_currentNode.choices.Length, MaxChoices);
            for (int i = 0; i < count; i++)
            {
                var choice = _currentNode.choices[i];
                var btn = new Button(() => OnChoiceSelected(choice.nextNode))
                {
                    text = $"{i+1}     {choice.choiceText}"
                };
                btn.AddToClassList("dialogue-choice-btn");
                _choicesContainer.Add(btn);
            }

            _choicesContainer.style.display = DisplayStyle.Flex;
        }

        private void OnChoiceSelected(DialogueNode nextNode)
        {
            ShowNode(nextNode);
        }

        private void EndDialogue()
        {
            if (GameStateManager.Instance != null && GameStateManager.Instance.IsPanelOpen(PanelId))
                GameStateManager.Instance.ClosePanel(PanelId);
            else ResetDialogue();
        }

        private void ResetDialogue()
        {
            if (_typewriterCoroutine != null)
                StopCoroutine(_typewriterCoroutine);

            _currentNode = null;
            _currentNPC = null;
            _isTyping = false;

            Hide();
            DialogueStateChangedEvent.Publish(false);
        }

        private void Show()
        {
            if (_dialoguePanel != null)
                _dialoguePanel.style.display = DisplayStyle.Flex;
        }

        private void Hide()
        {
            if (_dialoguePanel != null)
                _dialoguePanel.style.display = DisplayStyle.None;
        }

        // ------------------------------------------------------------------ //
        //  Programmatic UI Construction
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Builds the dialogue box. Structure only — every colour, size and spacing
        /// decision belongs to Dialogue.uss. This method used to set them inline, and
        /// because inline styles outrank USS, the panel stayed flat grey no matter what
        /// the stylesheet said.
        /// </summary>
        private void BuildUI(VisualElement root)
        {
            _dialoguePanel = new VisualElement { name = "DialoguePanel" };
            _dialoguePanel.AddToClassList("dialogue-panel");
            _dialoguePanel.AddToClassList("dialogue-panel--anchored");

            var topSection = new VisualElement { name = "DialogueTop" };
            topSection.AddToClassList("dialogue-speaker");

            _portraitImage = new VisualElement { name = "Portrait" };
            _portraitImage.AddToClassList("dialogue-portrait");
            _portraitImage.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);

            var textColumn = new VisualElement { name = "DialogueTextColumn" };
            textColumn.style.flexGrow = 1;

            _nameLabel = new Label { name = "NPCName" };
            _nameLabel.AddToClassList("dialogue-name");

            _textLabel = new Label { name = "DialogueText" };
            _textLabel.AddToClassList("dialogue-text");

            textColumn.Add(_nameLabel);
            textColumn.Add(_textLabel);

            topSection.Add(_portraitImage);
            topSection.Add(textColumn);

            _choicesContainer = new VisualElement { name = "ChoicesContainer" };
            _choicesContainer.AddToClassList("dialogue-choices");

            _dialoguePanel.Add(topSection);
            _dialoguePanel.Add(_choicesContainer);

            root.Add(_dialoguePanel);
        }
    }
}

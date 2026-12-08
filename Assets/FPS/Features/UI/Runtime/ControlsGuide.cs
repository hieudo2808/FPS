using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace FPS
{
    internal static class ControlsGuide
    {
        internal readonly struct Card
        {
            public readonly string Action, Label;

            public Card(string action, string label = null)
            {
                Action = action;
                Label = label ?? action;
            }
        }

        private static readonly Card[] cards =
        {
            new("Move"), new("Look"), new("Sprint"), new("Crouch"), new("Jump"),
            new("Interact"), new("ObjectiveScan", "Objective scan"), new("Journal"),
            new("Inventory"), new("Reload"), new("Aim"), new("Fire")
        };

        private static readonly string[] moveParts = { "up", "left", "down", "right" };
        private static readonly string[] defaultMoveKeys = { "W", "A", "S", "D" };

        public static IReadOnlyList<Card> Cards => cards;

        public static bool HasAction(Card card, InputActionAsset actions) => actions?.FindAction(card.Action) != null;

        public static (int start, int count) OpeningCards(double seconds) => seconds switch
        {
            < 0 or >= 60 => default,
            < 12 => (0, 3),
            < 30 => (5, 2),
            _ => (7, 3)
        };

        public static IReadOnlyList<string> Keys(Card card, InputManager input)
        {
            if (card.Action != "Move" || input?.PromptUsesGamepad == true)
            {
                string label = input?.GetPromptDisplayName(card.Action) ?? "--";
                if (card.Action == "Look" && input?.GetPromptBindingPath(card.Action) == "<Mouse>/delta") label = "Mouse";
                return new[] { label };
            }

            return MoveKeys(input?.ActionsAsset?.FindAction("Move"));
        }

        internal static IReadOnlyList<string> MoveKeys(InputAction action)
        {
            if (action == null) return defaultMoveKeys;

            var keys = new[] { "--", "--", "--", "--" };
            for (int i = 0; i < action.bindings.Count; i++)
            {
                var binding = action.bindings[i];
                if (!binding.isPartOfComposite) continue;
                int part = Array.FindIndex(moveParts, name => string.Equals(name, binding.name, StringComparison.OrdinalIgnoreCase));
                if (part >= 0 && keys[part] == "--" && !string.IsNullOrEmpty(binding.effectivePath))
                    keys[part] = action.GetBindingDisplayString(i, InputBinding.DisplayStringOptions.DontIncludeInteractions);
            }
            return keys;
        }
    }

    internal sealed class OpeningControls
    {
        private double? started;
        private bool dismissed;

        public (int start, int count) Observe(CampaignChapter chapter, CampaignPhase phase,
            double now, double phaseStarted, bool combat)
        {
            if (combat || chapter != CampaignChapter.Factory) dismissed = true;
            if (dismissed || phase != CampaignPhase.Exploring) return default;

            started ??= phaseStarted;
            double elapsed = now - started.Value;
            if (elapsed >= 60) dismissed = true;
            return ControlsGuide.OpeningCards(elapsed);
        }

        public void Reset()
        {
            started = null;
            dismissed = false;
        }
    }
}

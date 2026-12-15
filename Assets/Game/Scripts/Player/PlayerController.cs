using Game.Characters;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Player
{
    /// <summary>Keyboard and mouse for the operator the player wears. It only fills in the operator's input.</summary>
    [DefaultExecutionOrder(-50)]
    public sealed class PlayerController : MonoBehaviour
    {
        public Operator op;
        public float sensitivity = 0.075f;      // degrees per mouse count
        /// <summary>The player's own multiplier, set in the menu and remembered.</summary>
        public static float SensitivityScale = 1f;
        public bool inputEnabled = true;

        /// <summary>Scripted input for demos and automated tests; used instead of the devices while set.</summary>
        public bool scripted;
        public OperatorInput script;

        bool _crouch;
        float _reloadHeld = -1f;

        void Update()
        {
            if (op == null || !op.Alive) return;
            if (scripted)
            {
                op.input = script;
                script.firePressed = script.reload = script.check = script.inspect = script.mode = script.jump = false;
                script.select = 0;
                script.look = Vector2.zero;
                return;
            }

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var i = new OperatorInput();
            if (!inputEnabled || (!TouchPad.Active && (kb == null || mouse == null || Cursor.lockState != CursorLockMode.Locked)) || (TouchPad.Active && Game.Match.MatchManager.Instance != null && Game.Match.MatchManager.Instance.BuyOpen))
            {
                _reloadHeld = -1f;
                op.input = i;
                return;
            }

            i.move = TouchPad.Active ? TouchPad.Move : new Vector2((kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f), (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f));
            Vector2 d = (TouchPad.Active ? TouchPad.Look : mouse.delta.ReadValue());
            float slow = Mathf.Lerp(1f, 0.6f, op.AdsAmount);
            i.look = TouchPad.Active
                ? d * (.145f * Mathf.Lerp(1f, MobileOptions.P.focus, op.AdsAmount))
                : d * (sensitivity * SensitivityScale * slow);
            i.sprint = (TouchPad.Active ? TouchPad.Hold(Key.LeftShift) : kb.leftShiftKey.isPressed);
            if ((TouchPad.Active ? TouchPad.Press(Key.C) : kb.cKey.wasPressedThisFrame)) _crouch = !_crouch;
            if (i.sprint && i.move.y > 0.5f) _crouch = false;
            i.crouch = _crouch || (TouchPad.Active ? TouchPad.Hold(Key.LeftCtrl) : kb.leftCtrlKey.isPressed);
            i.ads = TouchPad.Active ? TouchPad.Hold(Key.Z) : mouse.rightButton.isPressed;
            i.fire = TouchPad.Active ? TouchPad.Hold(Key.X) : mouse.leftButton.isPressed;
            i.firePressed = TouchPad.Active ? TouchPad.Press(Key.X) : mouse.leftButton.wasPressedThisFrame;
            i.leanLeft = (TouchPad.Active ? TouchPad.Hold(Key.Q) : kb.qKey.isPressed);
            i.leanRight = (TouchPad.Active ? TouchPad.Hold(Key.E) : kb.eKey.isPressed);
            i.mode = (TouchPad.Active ? TouchPad.Press(Key.V) : kb.vKey.wasPressedThisFrame);
            i.jump = (TouchPad.Active ? TouchPad.Press(Key.Space) : kb.spaceKey.wasPressedThisFrame);
            i.inspect = (TouchPad.Active ? TouchPad.Press(Key.T) : kb.tKey.wasPressedThisFrame);
            i.use = (TouchPad.Active ? TouchPad.Hold(Key.F) : kb.fKey.isPressed);
            // with the buy list open the number keys buy
            var match = Game.Match.MatchManager.Instance;
            bool buying = match != null && match.BuyOpen;
            if (!buying && (TouchPad.Active ? TouchPad.Press(Key.Digit1) : kb.digit1Key.wasPressedThisFrame)) i.select = 1;
            if (!buying && (TouchPad.Active ? TouchPad.Press(Key.Digit2) : kb.digit2Key.wasPressedThisFrame)) i.select = 2;

            // R: a tap changes the magazine, holding it pulls the magazine to look at what is left.
            if ((TouchPad.Active ? TouchPad.Press(Key.R) : kb.rKey.wasPressedThisFrame)) _reloadHeld = 0f;
            if (_reloadHeld >= 0f)
            {
                _reloadHeld += Time.deltaTime;
                if (_reloadHeld > 0.32f) { i.check = true; _reloadHeld = -1f; }
                else if ((TouchPad.Active ? TouchPad.Released(Key.R) : kb.rKey.wasReleasedThisFrame)) { i.reload = true; _reloadHeld = -1f; }
            }
            op.input = i;
        }
    }
}

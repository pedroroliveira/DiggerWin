using Garimpo.Core.Grid;
using Microsoft.Xna.Framework.Input;

namespace Garimpo.Input;

public enum InputAction
{
    Up,
    Down,
    Left,
    Right,
    Fire,
    Confirm,
    Pause,
    Restart,
    Mute,
    Fullscreen,
    Back,
    Quit,
}

/// <summary>
/// Teclado com distinção entre tecla pressionada (borda de descida), mantida e liberada.
/// Ao perder o foco tudo é limpo e as teclas que continuarem seguras são ignoradas até
/// serem soltas (evita ações "fantasmas" ao voltar para a janela).
/// </summary>
public sealed class InputManager
{
    private static readonly Dictionary<InputAction, Keys[]> Bindings = new()
    {
        [InputAction.Up] = new[] { Keys.Up, Keys.W },
        [InputAction.Down] = new[] { Keys.Down, Keys.S },
        [InputAction.Left] = new[] { Keys.Left, Keys.A },
        [InputAction.Right] = new[] { Keys.Right, Keys.D },
        [InputAction.Fire] = new[] { Keys.Space, Keys.F1 },
        [InputAction.Confirm] = new[] { Keys.Enter },
        [InputAction.Pause] = new[] { Keys.P, Keys.Escape },
        [InputAction.Restart] = new[] { Keys.R },
        [InputAction.Mute] = new[] { Keys.M },
        [InputAction.Fullscreen] = new[] { Keys.F11 },
        [InputAction.Back] = new[] { Keys.Escape, Keys.Back },
        [InputAction.Quit] = new[] { Keys.Q },
    };

    private static readonly Direction[] DirectionOrder = { Direction.Up, Direction.Down, Direction.Left, Direction.Right };

    private readonly Keys[][] _bindingArray;
    private readonly Direction[] _held = new Direction[4];
    private int _heldCount;
    private KeyboardState _prev;
    private KeyboardState _curr;
    private bool _suppressed;

    public InputManager()
    {
        _bindingArray = new Keys[Enum.GetValues<InputAction>().Length][];
        foreach (var (action, keys) in Bindings)
        {
            _bindingArray[(int)action] = keys;
        }
    }

    /// <summary>Direção mantida mais recente (a última pressionada tem prioridade).</summary>
    public Direction HeldDirection => _heldCount > 0 ? _held[_heldCount - 1] : Direction.None;

    public void Update(bool windowActive)
    {
        _prev = _curr;
        _curr = windowActive ? Keyboard.GetState() : default;

        if (_suppressed)
        {
            if (_curr.GetPressedKeyCount() == 0)
            {
                _suppressed = false;
            }

            _prev = _curr;
        }

        UpdateDirections();
    }

    /// <summary>Esquece o estado atual (perda/retomada de foco, troca de tela).</summary>
    public void Clear()
    {
        _suppressed = true;
        _prev = default;
        _curr = default;
        _heldCount = 0;
    }

    public bool IsDown(Keys key) => !_suppressed && _curr.IsKeyDown(key);

    public bool WasPressed(Keys key) => !_suppressed && _curr.IsKeyDown(key) && !_prev.IsKeyDown(key);

    public bool WasReleased(Keys key) => !_suppressed && !_curr.IsKeyDown(key) && _prev.IsKeyDown(key);

    public bool Held(InputAction action)
    {
        foreach (var k in _bindingArray[(int)action])
        {
            if (IsDown(k))
            {
                return true;
            }
        }

        return false;
    }

    public bool Pressed(InputAction action)
    {
        foreach (var k in _bindingArray[(int)action])
        {
            if (WasPressed(k))
            {
                return true;
            }
        }

        return false;
    }

    public bool Released(InputAction action)
    {
        if (Held(action))
        {
            return false;
        }

        foreach (var k in _bindingArray[(int)action])
        {
            if (WasReleased(k))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Letra A–Z digitada neste quadro (para as iniciais do ranking).</summary>
    public bool TryGetTypedLetter(out char letter)
    {
        for (var k = Keys.A; k <= Keys.Z; k++)
        {
            if (WasPressed(k))
            {
                letter = (char)('A' + (k - Keys.A));
                return true;
            }
        }

        letter = '\0';
        return false;
    }

    private void UpdateDirections()
    {
        foreach (var d in DirectionOrder)
        {
            var action = d switch
            {
                Direction.Up => InputAction.Up,
                Direction.Down => InputAction.Down,
                Direction.Left => InputAction.Left,
                _ => InputAction.Right,
            };
            bool held = Held(action);
            int index = Array.IndexOf(_held, d, 0, _heldCount);
            if (held && index < 0)
            {
                _held[_heldCount++] = d; // recém-pressionada vai para o topo
            }
            else if (!held && index >= 0)
            {
                Array.Copy(_held, index + 1, _held, index, _heldCount - index - 1);
                _heldCount--;
            }
        }
    }
}

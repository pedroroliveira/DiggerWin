using System.Globalization;
using Garimpo.Core.Grid;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Garimpo.Rendering;

/// <summary>
/// Partículas, textos flutuantes de pontuação, animações de impacto e tremor de tela.
/// Tudo em vetores fixos pré-alocados: nenhuma alocação durante o jogo.
/// </summary>
public sealed class Effects
{
    private const int MaxParticles = 384;
    private const int MaxPopups = 24;
    private const int MaxAnims = 16;

    private static readonly Dictionary<int, string> PointTexts = new();

    private readonly Particle[] _particles = new Particle[MaxParticles];
    private readonly PopupText[] _popups = new PopupText[MaxPopups];
    private readonly Anim[] _anims = new Anim[MaxAnims];
    private readonly Random _rnd = new(2024);
    private int _pCursor;
    private int _popCursor;
    private int _animCursor;
    private float _shakeTime;
    private float _shakeMagnitude;

    public float FlashTime { get; private set; }

    public Color FlashColor { get; private set; }

    public static string Points(int points)
    {
        if (!PointTexts.TryGetValue(points, out var s))
        {
            s = points.ToString(CultureInfo.InvariantCulture);
            PointTexts[points] = s;
        }

        return s;
    }

    public void Clear()
    {
        Array.Clear(_particles);
        Array.Clear(_popups);
        Array.Clear(_anims);
        _shakeTime = 0f;
        FlashTime = 0f;
    }

    public void Update(float dt)
    {
        for (int i = 0; i < _particles.Length; i++)
        {
            ref var p = ref _particles[i];
            if (p.Life <= 0f)
            {
                continue;
            }

            p.Life -= dt;
            p.Vy += p.Gravity * dt;
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
        }

        for (int i = 0; i < _popups.Length; i++)
        {
            ref var p = ref _popups[i];
            if (p.Life > 0f)
            {
                p.Life -= dt;
                p.Y -= 14f * dt;
            }
        }

        for (int i = 0; i < _anims.Length; i++)
        {
            if (_anims[i].Active)
            {
                _anims[i].Age += dt;
                if (_anims[i].Age > 0.24f)
                {
                    _anims[i].Active = false;
                }
            }
        }

        if (_shakeTime > 0f)
        {
            _shakeTime -= dt;
        }

        if (FlashTime > 0f)
        {
            FlashTime -= dt;
        }
    }

    public Point ShakeOffset(float time)
    {
        if (_shakeTime <= 0f)
        {
            return Point.Zero;
        }

        float m = _shakeMagnitude * Math.Min(1f, _shakeTime * 6f);
        return new Point((int)MathF.Round(MathF.Sin(time * 91f) * m), (int)MathF.Round(MathF.Cos(time * 73f) * m));
    }

    public void Shake(float seconds, float magnitude)
    {
        if (_shakeTime <= 0f)
        {
            _shakeMagnitude = 0f; // tremor anterior já acabou
        }

        _shakeTime = Math.Max(_shakeTime, seconds);
        _shakeMagnitude = Math.Max(_shakeMagnitude, magnitude);
    }

    public void Flash(Color color, float seconds)
    {
        FlashColor = color;
        FlashTime = seconds;
    }

    public void Burst(Vec2 at, int count, Color a, Color b, float speed, float life, float gravity = 120f, int size = 1)
    {
        for (int i = 0; i < count; i++)
        {
            ref var p = ref _particles[_pCursor];
            _pCursor = (_pCursor + 1) % _particles.Length;
            float ang = (float)(_rnd.NextDouble() * Math.PI * 2);
            float sp = speed * (0.35f + (float)_rnd.NextDouble() * 0.65f);
            p.X = at.X;
            p.Y = at.Y;
            p.Vx = MathF.Cos(ang) * sp;
            p.Vy = MathF.Sin(ang) * sp - speed * 0.3f;
            p.Life = life * (0.6f + (float)_rnd.NextDouble() * 0.4f);
            p.MaxLife = p.Life;
            p.Gravity = gravity;
            p.Color = _rnd.Next(2) == 0 ? a : b;
            p.Size = (byte)size;
        }
    }

    public void Popup(Vec2 at, string text, Color color)
    {
        ref var p = ref _popups[_popCursor];
        _popCursor = (_popCursor + 1) % _popups.Length;
        p.X = at.X;
        p.Y = at.Y - 6f;
        p.Life = 1.0f;
        p.Text = text;
        p.Color = color;
    }

    public void Impact(Vec2 at)
    {
        ref var a = ref _anims[_animCursor];
        _animCursor = (_animCursor + 1) % _anims.Length;
        a.X = at.X;
        a.Y = at.Y;
        a.Age = 0f;
        a.Active = true;
    }

    public void Draw(SpriteBatch sb, Assets assets, int ox, int oy)
    {
        var tex = assets.Sprites;
        var px = assets.S.Pixel;
        for (int i = 0; i < _anims.Length; i++)
        {
            ref var a = ref _anims[i];
            if (!a.Active)
            {
                continue;
            }

            int frame = Math.Min(2, (int)(a.Age / 0.08f));
            sb.Draw(tex, new Rectangle(ox + (int)a.X - 8, oy + (int)a.Y - 8, 16, 16), assets.S.Impact[frame], Color.White);
        }

        for (int i = 0; i < _particles.Length; i++)
        {
            ref var p = ref _particles[i];
            if (p.Life <= 0f)
            {
                continue;
            }

            float alpha = Math.Clamp(p.Life / (p.MaxLife * 0.5f), 0f, 1f);
            sb.Draw(tex, new Rectangle(ox + (int)p.X, oy + (int)p.Y, p.Size, p.Size), px, p.Color * alpha);
        }

        var font = assets.Font;
        for (int i = 0; i < _popups.Length; i++)
        {
            ref var p = ref _popups[i];
            if (p.Life <= 0f || p.Text is null)
            {
                continue;
            }

            float alpha = Math.Clamp(p.Life * 2f, 0f, 1f);
            int x = ox + (int)p.X - font.Measure(p.Text) / 2;
            int y = oy + (int)p.Y - font.LineHeight / 2;
            font.Draw(sb, p.Text, x + 1, y + 1, Color.Black * alpha);
            font.Draw(sb, p.Text, x, y, p.Color * alpha);
        }
    }

    private struct Particle
    {
        public float X;
        public float Y;
        public float Vx;
        public float Vy;
        public float Life;
        public float MaxLife;
        public float Gravity;
        public Color Color;
        public byte Size;
    }

    private struct PopupText
    {
        public float X;
        public float Y;
        public float Life;
        public string? Text;
        public Color Color;
    }

    private struct Anim
    {
        public float X;
        public float Y;
        public float Age;
        public bool Active;
    }
}

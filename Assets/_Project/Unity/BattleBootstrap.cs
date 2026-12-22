using System;
using System.Linq;
using UnityEngine;

namespace Meowzooka
{
    public sealed class BattleBootstrap : MonoBehaviour, IBeatClock
    {
        public FighterData player;
        public FighterData[] monsters = Array.Empty<FighterData>();
        public SoundEntry[] sounds = Array.Empty<SoundEntry>();
        public IconEntry[] icons = Array.Empty<IconEntry>();
        public int seed = 12345;
        [Min(1)] public int bpm = 60, maxRounds = 30;
        [Range(1, 2)] public float speed = 1;

        public double Now => AudioSettings.dspTime;
        BattleFactory factory;
        BattleController battle;
        SoundManager audioPool;
        ImageManager images;
        Fighter hero;
        Fighter[] enemies;
        int stage, selected;
        bool started, pausedByApp;

        // Unity freezes DSP time and scheduled sources together while the listener is paused.
        void OnApplicationPause(bool paused)
        {
            if (paused && isActiveAndEnabled && !AudioListener.pause)
            {
                AudioListener.pause = true;
                pausedByApp = true;
            }
            else if (!paused && pausedByApp)
            {
                AudioListener.pause = false;
                pausedByApp = false;
            }
        }

        static Fighter Demo(int bazooka)
        {
            var set = new[]
            {
                new CardDefinition(1, CardTag.Projectile, effects: new ICardEffect[] { new Damage() }),
                new CardDefinition(2, CardTag.None, effects: new ICardEffect[] { new Buff(100) }),
                new CardDefinition(3, CardTag.Projectile, 1, effects: new ICardEffect[] { new Damage(50) }),
                new CardDefinition(4, CardTag.None, effects: new ICardEffect[] { new AddShield(5) }),
                new CardDefinition(5, CardTag.Blank)
            };
            return new Fighter(Enumerable.Range(0, 20).Select(i => set[i % set.Length]),
                health: 75, bazooka: bazooka);
        }

        void OnEnable()
        {
            factory = new BattleFactory(this, seed);
            hero = player ? player.Build() : Demo(1);
            enemies = monsters.Length == 0 ? new[] { Demo(2), Demo(3) }
                : monsters.Select(m => m.Build()).ToArray();
            images = new ImageManager(icons);
            audioPool = new SoundManager(gameObject, sounds);
            audioPool.Prepare(hero);
            foreach (var enemy in enemies) audioPool.Prepare(enemy);
            stage = 0;
            started = false;
        }

        void Begin()
        {
            selected = -1;
            battle = factory.Create(hero, enemies[stage], bpm, maxRounds);
            battle.Planned += audioPool.Schedule;
            battle.SlotPlayed += Select;
            battle.RequestSpeed(speed);
            battle.Start();
            started = true;
        }

        void Select(CardCommand command, Phase phase) => selected = command.Index;

        void Update()
        {
            if (AudioListener.pause) return;
            if (!started)
            {
                if (audioPool.Ready()) Begin();
                return;
            }
            battle.RequestSpeed(speed);
            battle.Tick();
            if (battle.Result == Outcome.Victory && stage + 1 < enemies.Length)
            {
                Disconnect();
                stage++;
                Begin();
            }
        }

        void Disconnect()
        {
            if (battle == null) return;
            battle.Planned -= audioPool.Schedule;
            battle.SlotPlayed -= Select;
            battle = null;
        }

        void OnDisable()
        {
            Disconnect();
            OnApplicationPause(false);
            audioPool?.Dispose();
            audioPool = null;
        }

        static string Stats(Combatant c) =>
            $"HP {c.Health}   Shield {c.Shield}   ATK {c.Attack}   Next +{c.NextPercent}%";

        static readonly Color[] Colors = { Color.white, Color.white, Color.yellow,
            Color.green, Color.cyan, Color.red, Color.gray };

        void OnGUI()
        {
            if (battle == null) return;
            GUILayout.BeginArea(new Rect(10, 10, Screen.width - 20, Screen.height - 20));
            GUILayout.Label($"Enemy {stage + 1}/{enemies.Length}   Round {battle.Round}   {battle.Result}");
            GUILayout.Label("Player  " + Stats(battle.Player));
            GUILayout.Label("Enemy   " + Stats(battle.Enemy));
            var plan = battle.Current;
            if (plan != null)
            {
                GUILayout.Label((plan.Actor == battle.Player ? "Player " : "Enemy ") + battle.Phase);
                GUILayout.BeginHorizontal();
                var original = GUI.color;
                for (int i = 0; i < plan.Cards.Count; i++)
                {
                    var card = plan.Cards[i];
                    GUI.color = Colors[(int)card.Type];
                    string text = i == selected ? $"[{card.Type}]" : card.Type.ToString();
                    var icon = images.Get(card.IconId);
                    GUILayout.Label(text);
                    if (icon)
                    {
                        var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(icon);
                        GUI.DrawTextureWithTexCoords(GUILayoutUtility.GetRect(24, 24), icon.texture,
                            new Rect(uv.x, uv.y, uv.z - uv.x, uv.w - uv.y));
                    }
                }
                GUI.color = original;
                GUILayout.EndHorizontal();
            }
            GUILayout.Label($"Speed {speed:0.0}x");
            speed = GUILayout.HorizontalSlider(speed, 1, 2);
            if (battle.Result != Outcome.Playing && GUILayout.Button("Restart"))
            {
                Disconnect();
                factory = new BattleFactory(this, seed);
                stage = 0;
                Begin();
            }
            GUILayout.EndArea();
        }
    }
}

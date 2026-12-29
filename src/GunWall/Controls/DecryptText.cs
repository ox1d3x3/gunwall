using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace GunWall.Controls;

/// <summary>
/// A word that decrypts itself (0.99.278): scrambled characters that lock into place from
/// left to right. The word itself is there from the first frame, for screen readers and
/// for whatever reads Text once it is over; only what is drawn is scrambled.
/// </summary>
public static class DecryptText
{
    public const int LengthMs = 800;
    private const int FrameMs = 40, FirstLockMs = 160;
    private const string Noise = "0123456789ABCDEF#$%&";

    /// <summary>With <paramref name="motion"/> off the word is simply set.</summary>
    public static void Play(TextBlock text, string word, bool motion)
    {
        text.BeginAnimation(TextBlock.TextProperty, null);
        text.ClearValue(TextBlock.TextEffectsProperty);
        text.Text = word;
        AutomationProperties.SetName(text, word);
        if (!motion || word.Length == 0) return;

        var length = TimeSpan.FromMilliseconds(LengthMs);
        var letters = new StringAnimationUsingKeyFrames { Duration = length, FillBehavior = FillBehavior.Stop };
        var from = new Int32AnimationUsingKeyFrames { Duration = length };
        var count = new Int32AnimationUsingKeyFrames { Duration = length };
        var one = new Int32AnimationUsingKeyFrames { Duration = length };
        for (int at = 0; at < LengthMs; at += FrameMs)
        {
            int locked = Math.Clamp((at - FirstLockMs) * word.Length / (LengthMs - FirstLockMs), 0, word.Length);
            var time = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(at));
            letters.KeyFrames.Add(new DiscreteStringKeyFrame(string.Create(word.Length, locked, (to, n) =>
            {
                for (int i = 0; i < to.Length; i++) to[i] = i < n || word[i] == ' ' ? word[i] : Scrambled(word[i]);
            }), time));
            from.KeyFrames.Add(new DiscreteInt32KeyFrame(locked, time));
            count.KeyFrames.Add(new DiscreteInt32KeyFrame(word.Length - locked, time));
            one.KeyFrames.Add(new DiscreteInt32KeyFrame(Math.Min(1, word.Length - locked), time));
        }

        // What is still scrambled is grey; the character being decrypted has the brand's colour.
        var rest = new TextEffect { Foreground = text.TryFindResource("TextTertiary") as Brush };
        var next = new TextEffect { Foreground = text.TryFindResource("BlockText") as Brush };
        var effects = new TextEffectCollection { rest, next };
        text.TextEffects = effects;
        letters.Completed += (_, _) =>
        {
            if (text.TextEffects != effects) return;   // another word has started since
            text.BeginAnimation(TextBlock.TextProperty, null);
            text.ClearValue(TextBlock.TextEffectsProperty);
        };
        rest.BeginAnimation(TextEffect.PositionStartProperty, from);
        rest.BeginAnimation(TextEffect.PositionCountProperty, count);
        next.BeginAnimation(TextEffect.PositionStartProperty, from);
        next.BeginAnimation(TextEffect.PositionCountProperty, one);
        text.BeginAnimation(TextBlock.TextProperty, letters);
    }

    /// <summary>Never the right character: that would look locked and then change again.</summary>
    private static char Scrambled(char right)
    {
        char c;
        do c = Noise[Random.Shared.Next(Noise.Length)]; while (c == right);
        return c;
    }
}

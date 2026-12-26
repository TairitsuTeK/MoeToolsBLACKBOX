using System.Windows;
using System.Windows.Input;

namespace MoeMediaPlayer;

public partial class MainWindow
{
    private void PrevTrack()
    {
        if (_playlist.Count == 0) return;
        if (_playMode == PlayModes.Shuffle)
        {
            PlayIndex(PickShufflePrev());
            return;
        }
        StepTrack(-1);
    }

    private void NextTrack()
    {
        if (_playlist.Count == 0) return;
        if (_playMode == PlayModes.Shuffle)
        {
            PlayIndex(PickShuffleNext());
            return;
        }
        StepTrack(1);
    }

    private void StepTrack(int delta)
    {
        if (_playlist.Count == 0) return;
        int next = _currentIndex < 0 ? 0 : (_currentIndex + delta + _playlist.Count) % _playlist.Count;
        PlayIndex(next);
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _morePopup != null && _morePopup.IsOpen)
        {
            CloseMorePopup();
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Space)
        {
            TogglePlay();
            e.Handled = true;
        }
        else if (e.Key == Key.Left)
        {
            SeekRelative(-5000);
            e.Handled = true;
        }
        else if (e.Key == Key.Right)
        {
            SeekRelative(5000);
            e.Handled = true;
        }
        else if (e.Key == Key.Up)
        {
            AdjustVolume(5);
            e.Handled = true;
        }
        else if (e.Key == Key.Down)
        {
            AdjustVolume(-5);
            e.Handled = true;
        }
        else if (e.Key == Key.M)
        {
            ToggleMute();
            e.Handled = true;
        }
        else if (e.Key == Key.O && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            OpenFiles();
            e.Handled = true;
        }
        else if (e.Key == Key.OemComma && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            OpenSettings();
            e.Handled = true;
        }
    }
}

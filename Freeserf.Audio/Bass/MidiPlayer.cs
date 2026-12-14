using Freeserf.Data;

namespace Freeserf.Audio.Bass
{
    internal class MidiPlayer : MusicPlayer
    {
        public MidiPlayer(DataSource dataSource)
            : base(dataSource)
        {

        }

        protected override Audio.ITrack CreateTrack(int trackID)
        {
            if (trackID == (int)Audio.TypeMidi.Intro)
            {
                var introMusic = TitleScreenData.Current?.IntroMusic;

                if (introMusic == null)
                    return null;

                return new MidiMusic(new XMI(new Data.Buffer(introMusic)));
            }

            var music = AudioImpl.GetMusicTrackData(dataSource, trackID);

            if (DataSource.DosMusic(dataSource))
                return new MidiMusic(new XMI(music));

            throw new ExceptionFreeserf(ErrorSystemType.Data, $"Only DOS data uses MIDI music");
        }
    }
}

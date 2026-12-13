using System;
using System.Globalization;
using System.IO;
using Freeserf.Localization;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Freeserf.Test.Freeserf.Core
{
    [TestClass]
    [DoNotParallelize]
    public class OptionsConfigTests
    {
        string directory;
        string snapshot;
        CultureInfo originalResourceCulture;
        CultureInfo originalCulture;
        CultureInfo originalUICulture;

        [TestInitialize]
        public void SaveSettings()
        {
            directory = Path.Combine(Path.GetTempPath(), "freeserf-options-" + Guid.NewGuid());
            Directory.CreateDirectory(directory);
            snapshot = Path.Combine(directory, "original.cfg");
            originalResourceCulture = Strings.Culture;
            originalCulture = CultureInfo.CurrentCulture;
            originalUICulture = CultureInfo.CurrentUICulture;
            Assert.IsTrue(UserConfig.Save(snapshot));
        }

        [TestCleanup]
        public void RestoreSettings()
        {
            Assert.IsTrue(UserConfig.Load(snapshot));
            Strings.Culture = originalResourceCulture;
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUICulture;
            Directory.Delete(directory, true);
        }

        string WriteConfig(string gameSection)
        {
            string filename = Path.Combine(directory, "user.cfg");
            File.WriteAllText(filename, "[game]\n" + gameSection);
            return filename;
        }

        [TestMethod]
        public void OptionsSavedByName_AreLoaded()
        {
            Assert.IsTrue(UserConfig.Load(WriteConfig("  options = FastBuilding, Default, FastMapClick\n")));

            Assert.IsTrue(UserConfig.Game.Options.HasFlag(Option.FastBuilding));
            Assert.IsTrue(UserConfig.Game.Options.HasFlag(Option.FastMapClick));
            Assert.IsFalse(UserConfig.Game.Options.HasFlag(Option.InvertScrolling));
            Assert.IsTrue(UserConfig.Game.Options.HasFlag(Option.MessagesImportant));
        }

        [TestMethod]
        public void NextGenControls_AreOnForOlderConfigFiles()
        {
            Assert.IsTrue(UserConfig.Load(WriteConfig("  options = FastBuilding, Default\n")));
            Assert.IsTrue(UserConfig.Game.Options.HasFlag(Option.NextGenControls));
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void NextGenControls_RoundTripThroughConfig(bool on)
        {
            UserConfig.Game.Options = on
                ? UserConfig.Game.Options | Option.NextGenControls
                : UserConfig.Game.Options & ~Option.NextGenControls;

            string filename = Path.Combine(directory, "roundtrip.cfg");
            Assert.IsTrue(UserConfig.Save(filename));
            UserConfig.Game.Options ^= Option.NextGenControls;
            Assert.IsTrue(UserConfig.Load(filename));

            Assert.AreEqual(on, UserConfig.Game.Options.HasFlag(Option.NextGenControls));
        }
    }
}

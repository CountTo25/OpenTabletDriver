using System;
using System.Linq;
using System.Numerics;
using Newtonsoft.Json;
using OpenTabletDriver.Configurations.Parsers.UCLogic;
using OpenTabletDriver.Desktop.Output;
using OpenTabletDriver.Desktop.Profiles;
using OpenTabletDriver.Desktop.Reflection;
using OpenTabletDriver.Plugin.Platform.Pointer;
using OpenTabletDriver.Plugin.Tablet;
using OpenTabletDriver.Tests.ConfigurationTest;
using Xunit;

namespace OpenTabletDriver.Tests
{
    public class GaomonRotationTest
    {
        private static TabletConfiguration S620 => TestData.DeviceConfigurationProvider.TabletConfigurations
            .Single(c => c.Name == "Gaomon S620");

        private static Profile CreateProfile(float rotation) => new()
        {
            Tablet = S620.Name,
            OutputMode = new PluginSettingStore(typeof(AbsoluteMode)),
            AbsoluteModeSettings = new AbsoluteModeSettings
            {
                Display = new AreaSettings { Width = 1920, Height = 1080, X = 960, Y = 540 },
                Tablet = new AreaSettings { Width = 165.1f, Height = 101.6f, X = 82.55f, Y = 50.8f, Rotation = rotation }
            },
            RelativeModeSettings = new RelativeModeSettings { RelativeRotation = rotation }
        };

        [Theory]
        [InlineData(0)]
        [InlineData(90)]
        [InlineData(180)]
        [InlineData(270)]
        public void ImportedSettingsAndRepeatedApplyKeepBothModesRotated(float rotation)
        {
            var original = CreateProfile(rotation);
            var json = JsonConvert.SerializeObject(original);
            Assert.DoesNotContain("RotationLocked", json);
            var profile = JsonConvert.DeserializeObject<Profile>(json)!;
            profile.ApplyRotationLock();
            profile.ApplyRotationLock();
            Assert.Equal(180, profile.AbsoluteModeSettings!.Tablet.Rotation);
            Assert.Equal(180, profile.RelativeModeSettings!.RelativeRotation);
            Assert.Equal(0, profile.AbsoluteModeSettings.Display.Rotation);
        }

        [Theory]
        [InlineData(0, 0, 1920, 1080)]
        [InlineData(33020, 0, 0, 1080)]
        [InlineData(0, 20320, 1920, 0)]
        [InlineData(33020, 20320, 0, 0)]
        [InlineData(16510, 10160, 960, 540)]
        public void PenReportsRotateOnceAndRetainPressureAndButtons(int x, int y, int expectedX, int expectedY)
        {
            var profile = CreateProfile(180);
            profile.ApplyRotationLock();
            var settings = profile.AbsoluteModeSettings!;
            var pointer = new TestPen();
            using var mode = new AbsoluteMode
            {
                Input = settings.Tablet.Area,
                Output = settings.Display.Area,
                Tablet = new TabletReference(S620, []),
                Pointer = pointer
            };
            var report = (ITabletReport)new UCLogicReportParser().Parse(
                [8, 0x83, (byte)x, (byte)(x >> 8), (byte)y, (byte)(y >> 8), 0, 16, 0, 0, 0, 0]);
            mode.Read(report);

            Assert.Equal(expectedX, pointer.Position.X, 2);
            Assert.Equal(expectedY, pointer.Position.Y, 2);
            Assert.Equal(4096f / 8191, pointer.Pressure);
            Assert.True(report.PenButtons[0]);
            Assert.False(report.PenButtons[1]);
        }

        [Fact]
        public void RelativeMotionReversesBothAxes()
        {
            var profile = CreateProfile(0);
            profile.ApplyRotationLock();
            using var mode = new RelativeMode
            {
                Tablet = new TabletReference(S620, []),
                Sensitivity = Vector2.One,
                ResetTime = TimeSpan.FromSeconds(10),
                Rotation = profile.RelativeModeSettings!.RelativeRotation
            };
            mode.Read(new TabletReport { Position = Vector2.Zero });
            var report = (ITabletReport)new UCLogicReportParser().Parse(
                [8, 0x80, 200, 0, 144, 1, 0, 0, 0, 0, 0, 0]);
            mode.Read(report);
            Assert.Equal(-1f, report.Position.X, 3);
            Assert.Equal(-2f, report.Position.Y, 3);
        }

        [Fact]
        public void UnrelatedProfilesKeepTheirOwnRotation()
        {
            var profile = CreateProfile(90);
            profile.Tablet = "Gaomon S630";
            profile.ApplyRotationLock();
            Assert.False(profile.RotationLocked);
            Assert.Equal(90, profile.AbsoluteModeSettings!.Tablet.Rotation);
            Assert.Equal(90, profile.RelativeModeSettings!.RelativeRotation);
        }

        private sealed class TestPen : IAbsolutePointer, IPressureHandler
        {
            public Vector2 Position { get; private set; }
            public float Pressure { get; private set; }
            public void SetPosition(Vector2 pos) => Position = pos;
            public void SetPressure(float percentage) => Pressure = percentage;
        }
    }
}

using PlateUpModLoader.Core;
using Xunit;

namespace PlateUpModLoader.Tests
{
    public class RemoveGuardTests
    {
        private readonly RemoveGuard _g = new RemoveGuard();
        private float _now;

        /// <summary>A press well after the one before.</summary>
        private bool Press(string id, ModCommand command) => _g.Press(id, command, _now += 1f);

        [Fact]
        public void Remove_RunsOnTheSecondPress()
        {
            Assert.False(Press("A", ModCommand.Remove));
            Assert.Equal("A", _g.ArmedId);
            Assert.True(Press("A", ModCommand.Remove));
            Assert.Null(_g.ArmedId);
        }

        [Fact]
        public void Remove_DoubleClickOnlyArms()
        {
            Assert.False(_g.Press("A", ModCommand.Remove, 10f));
            Assert.False(_g.Press("A", ModCommand.Remove, 10.2f));
            Assert.Equal("A", _g.ArmedId);
            Assert.False(_g.Press("A", ModCommand.Remove, 10.5f)); // still clicking: the wait starts again
            Assert.True(_g.Press("A", ModCommand.Remove, 11f));
        }

        [Fact]
        public void Remove_OfAnotherMod_OnlyArmsThatOne()
        {
            Press("A", ModCommand.Remove);
            Assert.False(Press("B", ModCommand.Remove));
            Assert.Equal("B", _g.ArmedId);
        }

        [Fact]
        public void OtherCommands_RunAtOnceAndDisarm()
        {
            Press("A", ModCommand.Remove);
            Assert.True(Press("A", ModCommand.Disable));
            Assert.Null(_g.ArmedId);
            Assert.False(Press("A", ModCommand.Remove));
        }

        [Fact]
        public void Reset_Disarms()
        {
            Press("A", ModCommand.Remove);
            _g.Reset();
            Assert.Null(_g.ArmedId);
            Assert.False(Press("A", ModCommand.Remove));
        }
    }
}

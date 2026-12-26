using PlateUpModLoader.Core;
using Xunit;

namespace PlateUpModLoader.Tests
{
    public class RemoveGuardTests
    {
        private readonly RemoveGuard _g = new RemoveGuard();

        [Fact]
        public void Remove_RunsOnTheSecondPress()
        {
            Assert.False(_g.Press("A", ModCommand.Remove));
            Assert.Equal("A", _g.ArmedId);
            Assert.True(_g.Press("A", ModCommand.Remove));
            Assert.Null(_g.ArmedId);
        }

        [Fact]
        public void Remove_OfAnotherMod_OnlyArmsThatOne()
        {
            _g.Press("A", ModCommand.Remove);
            Assert.False(_g.Press("B", ModCommand.Remove));
            Assert.Equal("B", _g.ArmedId);
        }

        [Fact]
        public void OtherCommands_RunAtOnceAndDisarm()
        {
            _g.Press("A", ModCommand.Remove);
            Assert.True(_g.Press("A", ModCommand.Disable));
            Assert.Null(_g.ArmedId);
            Assert.False(_g.Press("A", ModCommand.Remove));
        }

        [Fact]
        public void Reset_Disarms()
        {
            _g.Press("A", ModCommand.Remove);
            _g.Reset();
            Assert.Null(_g.ArmedId);
            Assert.False(_g.Press("A", ModCommand.Remove));
        }
    }
}

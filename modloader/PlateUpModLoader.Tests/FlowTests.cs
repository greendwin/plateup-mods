using System;
using System.Collections;
using System.Collections.Generic;
using PlateUpModLoader.Core;
using Xunit;

namespace PlateUpModLoader.Tests
{
    public class FlowTests
    {
        private static List<object> Pump(IEnumerator e)
        {
            var seen = new List<object>();
            while (e.MoveNext()) seen.Add(e.Current);
            return seen;
        }

        [Fact]
        public void RunsNestedStepsInPlace()
        {
            IEnumerator Inner() { yield return 2; yield return 3; }
            IEnumerator Outer() { yield return 1; yield return Inner(); yield return 4; }
            Assert.Equal(new object[] { 1, 2, 3, 4 }, Pump(Flow.Run(Outer(), e => throw e)));
        }

        [Fact]
        public void NestedExceptionIsReportedAndEveryFinallyRuns()
        {
            var log = new List<string>();
            IEnumerator Inner()
            {
                try { yield return 1; throw new InvalidOperationException("boom"); }
                finally { log.Add("inner"); }
            }
            IEnumerator Outer()
            {
                try { yield return Inner(); log.Add("unreachable"); }
                finally { log.Add("outer"); }
            }
            Assert.Equal(new object[] { 1 }, Pump(Flow.Run(Outer(), e => log.Add(e.Message))));
            Assert.Equal(new[] { "inner", "outer", "boom" }, log);
        }
    }
}

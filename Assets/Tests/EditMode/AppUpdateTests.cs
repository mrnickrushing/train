using Ironhorse.Core;
using NUnit.Framework;

namespace Ironhorse.Tests
{
    public class AppUpdateTests
    {
        [TestCase("2.5", "2.6", "", UpdateNeed.Offer)]
        [TestCase("2.5", "2.6", "2.5", UpdateNeed.Offer)]
        [TestCase("2.5", "2.6", "2.6", UpdateNeed.Must)]
        [TestCase("2.5", "2.10", "2.5.1", UpdateNeed.Must)]
        [TestCase("2.5", "2.5.0", "2.5.0", UpdateNeed.None)]
        [TestCase("2.6", "2.5", "2.6", UpdateNeed.None)]        // a test build ahead of the store
        [TestCase("2.5", "2.6", "3.0", UpdateNeed.Offer)]       // demanded, but not in the store
        [TestCase("2.5", null, "2.6", UpdateNeed.None)]
        [TestCase("2.5", "soon", "2.6", UpdateNeed.None)]
        [TestCase("2.5", "2.6", "all", UpdateNeed.Offer)]
        public void Need(string mine, string latest, string required, UpdateNeed need) { Assert.AreEqual(need, AppUpdate.Need(mine, latest, required)); }
    }
}

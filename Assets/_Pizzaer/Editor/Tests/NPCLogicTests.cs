#if UNITY_EDITOR
using NUnit.Framework;

// Proves Test Runner discovers EditMode tests in Assembly-CSharp-Editor (decision D-006).
// Real NPC logic tests are added with the Walker / Customer tasks.
public class NPCLogicTests
{
    [Test]
    public void DefaultRole_IsWalker()
    {
        Assert.AreEqual(NPCRole.Walker, default(NPCRole));
    }
}
#endif

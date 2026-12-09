namespace Markwardt.ControlScript.Tests;

public sealed class AtSpiRolesTests
{
    private readonly AtSpiRoles roles = new();

    [Theory]
    [InlineData(23u, "Window")]
    [InlineData(69u, "Window")]
    [InlineData(16u, "Dialog")]
    [InlineData(43u, "Button")]
    [InlineData(62u, "Button")]
    [InlineData(7u, "CheckBox")]
    [InlineData(44u, "RadioButton")]
    [InlineData(61u, "TextField")]
    [InlineData(79u, "TextField")]
    [InlineData(40u, "TextField")]
    [InlineData(29u, "Label")]
    [InlineData(33u, "Menu")]
    [InlineData(34u, "Menu")]
    [InlineData(35u, "MenuItem")]
    [InlineData(31u, "List")]
    [InlineData(32u, "ListItem")]
    [InlineData(55u, "Table")]
    [InlineData(56u, "TableCell")]
    [InlineData(37u, "Tab")]
    [InlineData(51u, "Slider")]
    [InlineData(11u, "ComboBox")]
    [InlineData(88u, "Link")]
    [InlineData(63u, "ToolBar")]
    [InlineData(54u, "StatusBar")]
    [InlineData(39u, "Panel")]
    [InlineData(27u, "Image")]
    [InlineData(48u, "ScrollBar")]
    [InlineData(65u, "Tree")]
    [InlineData(91u, "TreeItem")]
    [InlineData(82u, "Document")]
    [InlineData(60u, "Terminal")]
    public void RolesMapToAccessibleRoleMembers(uint role, string member)
        => Assert.Equal(member, roles.Map(role));

    [Theory]
    [InlineData(0u)]
    [InlineData(1u)]
    [InlineData(999u)]
    public void UnnamedRolesMapToNull(uint role)
        => Assert.Null(roles.Map(role));

    [Fact]
    public void EveryMappedRoleIsAMemberOfTheEnumeration()
    {
        for (uint role = 0; role < 130; role++)
        {
            if (roles.Map(role) is { } member)
            {
                Assert.NotNull(BuiltinEnumerations.Find("AccessibleRole")!.Find(member));
            }
        }
    }

    [Fact]
    public void EveryEnumerationMemberHasAtLeastOneRole()
    {
        foreach (EnumerationMember member in BuiltinEnumerations.Find("AccessibleRole")!.Members)
        {
            Assert.NotEmpty(roles.RolesOf(member.Name));
        }
    }

    [Fact]
    public void RolesOfListsEveryNumberOfAMember()
        => Assert.Equal([23u, 69u], roles.RolesOf("Window").Order());

    [Fact]
    public void OnlyPasswordTextIsAPassword()
    {
        Assert.True(roles.IsPassword(40));
        Assert.False(roles.IsPassword(61));
        Assert.False(roles.IsPassword(79));
    }

    [Theory]
    [InlineData(8, true)]
    [InlineData(12, true)]
    [InlineData(1, false)]
    [InlineData(31, true)]
    [InlineData(32, false)]
    [InlineData(40, true)]
    [InlineData(100, false)]
    [InlineData(-1, false)]
    public void StateBitsAreReadFromTheTwoWordSet(int state, bool expected)
        => Assert.Equal(expected, roles.HasState([(1u << 8) | (1u << 12) | (1u << 31), 1u << 8], state));

    [Fact]
    public void AnEmptyStateSetHasNoStates()
        => Assert.False(roles.HasState([], 8));
}

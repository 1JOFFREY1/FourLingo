using FourLingo.Web.Services;
using Xunit;

namespace FourLingo.Web.Tests;

public sealed class TokenStoreTests
{
    [Fact]
    public void Set_UpdatesTokenAndRaisesChanged()
    {
        var store = new TokenStore();
        var changes = 0;
        store.Changed += () => changes++;

        store.Set("access");

        Assert.Equal("access", store.AccessToken);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void Set_SameValue_DoesNotRaiseChanged()
    {
        var store = new TokenStore();
        store.Set("access");
        var changes = 0;
        store.Changed += () => changes++;

        store.Set("access");

        Assert.Equal(0, changes);
    }

    [Fact]
    public void Set_Null_ClearsTokenAndRaisesChanged()
    {
        var store = new TokenStore();
        store.Set("access");
        var changes = 0;
        store.Changed += () => changes++;

        store.Set(null);

        Assert.Null(store.AccessToken);
        Assert.Equal(1, changes);
    }
}
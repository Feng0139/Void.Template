using DryIoc;
using DryIoc.Microsoft.DependencyInjection;

namespace Void.Composition;

public static class CompositionRoot
{
    public static DryIocServiceProviderFactory CreateServiceProviderFactory()
        => new(new Container());
}

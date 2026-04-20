// netstandard2.0 does not ship IsExternalInit, which is required for the `record`
// init-only setter syntax. Supplying our own internal polyfill is the standard workaround
// for analyzer / source-generator projects that target netstandard2.0.
namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit { }
}

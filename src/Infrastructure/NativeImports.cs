using System.Runtime.InteropServices;

// Native Windows dependencies must not be resolved from an untrusted portable folder.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

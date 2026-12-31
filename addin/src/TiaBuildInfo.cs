using System;

namespace TIAgentAI
{
    /// <summary>Versión de TIA Portal con la que se compiló este paquete del Add-In.</summary>
    internal static class TiaBuildInfo
    {
        /// <summary>Versión del producto TIAgent AI (se actualiza en cada release).</summary>
        public const string ProductVersion = "0.17.0";

#if TIA_V19
        public static readonly string MajorVersion = "19";
        public static readonly string DisplayVersion = "V19";
        public static readonly int DefaultPort = 47831;
#elif TIA_V20
        public static readonly string MajorVersion = "20";
        public static readonly string DisplayVersion = "V20";
        public static readonly int DefaultPort = 47832;
#else
        public static readonly string MajorVersion = "21";
        public static readonly string DisplayVersion = "V21";
        public static readonly int DefaultPort = 47821;
#endif
    }
}

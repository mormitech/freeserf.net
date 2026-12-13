using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Freeserf
{
    /// <summary>
    /// In the macOS full screen mode (green window button or Window > Enter Full Screen)
    /// the system shows the menu bar when the mouse reaches the top of the screen and
    /// the dock when it reaches the dock edge. This hides both completely while the
    /// game window is in that mode, so they don't slide in during the game.
    ///
    /// The window delegate of GLFW does not implement
    /// window:willUseFullScreenPresentationOptions:, so it is added at runtime.
    /// </summary>
    static class MacFullscreen
    {
        const string ObjCLibrary = "/usr/lib/libobjc.A.dylib";

        // NSApplicationPresentationOptions
        const ulong HideDock = 1 << 1;
        const ulong HideMenuBar = 1 << 3;
        const ulong FullScreen = 1 << 10;

        [DllImport(ObjCLibrary)]
        static extern IntPtr objc_getClass(string name);

        [DllImport(ObjCLibrary)]
        static extern IntPtr sel_registerName(string name);

        [DllImport(ObjCLibrary)]
        static extern bool class_addMethod(IntPtr cls, IntPtr name, IntPtr imp, string types);

        static bool installed = false;

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
        static ulong WillUseFullScreenPresentationOptions(IntPtr self, IntPtr selector, IntPtr window, ulong proposedOptions)
        {
            // HideDock/HideMenuBar must not be combined with the auto-hide options of the proposal.
            return FullScreen | HideDock | HideMenuBar;
        }

        /// <summary>
        /// Must be called after the GLFW window was created.
        /// </summary>
        public static unsafe void Install()
        {
            if (installed || !OperatingSystem.IsMacOS())
                return;

            try
            {
                var delegateClass = objc_getClass("GLFWWindowDelegate");

                if (delegateClass == IntPtr.Zero)
                    return;

                var selector = sel_registerName("window:willUseFullScreenPresentationOptions:");
                delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, ulong, ulong> handler = &WillUseFullScreenPresentationOptions;

                // "Q@:@Q": returns NSUInteger, takes self, _cmd, NSWindow*, NSUInteger
                installed = class_addMethod(delegateClass, selector, (IntPtr)handler, "Q@:@Q");
            }
            catch (Exception ex)
            {
                Log.Warn.Write(ErrorSystemType.Application, "Unable to hide the dock and menu bar in full screen mode: " + ex.Message);
            }
        }
    }
}

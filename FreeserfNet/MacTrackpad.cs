using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Freeserf
{
    /// <summary>
    /// Trackpad support on macOS:
    /// - Tells a precise scroll (two-finger trackpad panning, Magic Mouse) apart from
    ///   a mouse wheel. GLFW reports both the same way, so the current NSEvent is asked.
    /// - Pinch to zoom. GLFW does not report the magnify gesture, so its content view
    ///   gets a magnifyWithEvent: method at runtime.
    /// </summary>
    static class MacTrackpad
    {
        const string ObjCLibrary = "/usr/lib/libobjc.A.dylib";
        const ulong NSEventTypeScrollWheel = 22;

        [DllImport(ObjCLibrary)]
        static extern IntPtr objc_getClass(string name);

        [DllImport(ObjCLibrary)]
        static extern IntPtr sel_registerName(string name);

        [DllImport(ObjCLibrary)]
        static extern bool class_addMethod(IntPtr cls, IntPtr name, IntPtr imp, string types);

        [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
        static extern IntPtr SendIntPtr(IntPtr receiver, IntPtr selector);

        [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
        static extern ulong SendULong(IntPtr receiver, IntPtr selector);

        [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
        static extern byte SendByte(IntPtr receiver, IntPtr selector);

        [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
        static extern double SendDouble(IntPtr receiver, IntPtr selector);

        static bool initialized = false;
        static IntPtr application = IntPtr.Zero;
        static IntPtr selCurrentEvent;
        static IntPtr selType;
        static IntPtr selHasPreciseScrollingDeltas;
        static IntPtr selScrollingDeltaX;
        static IntPtr selScrollingDeltaY;
        static IntPtr selMagnification;

        static Action<float> magnifyHandler = null;

        /// <summary>
        /// Must be called after the GLFW window was created.
        /// The handler gets the magnification of each pinch step (e.g. 0.02 = 2% larger).
        /// </summary>
        public static unsafe void Install(Action<float> onMagnify)
        {
            if (initialized || !OperatingSystem.IsMacOS())
                return;

            try
            {
                var applicationClass = objc_getClass("NSApplication");
                application = SendIntPtr(applicationClass, sel_registerName("sharedApplication"));
                selCurrentEvent = sel_registerName("currentEvent");
                selType = sel_registerName("type");
                selHasPreciseScrollingDeltas = sel_registerName("hasPreciseScrollingDeltas");
                selScrollingDeltaX = sel_registerName("scrollingDeltaX");
                selScrollingDeltaY = sel_registerName("scrollingDeltaY");
                selMagnification = sel_registerName("magnification");

                magnifyHandler = onMagnify;

                var contentViewClass = objc_getClass("GLFWContentView");

                if (contentViewClass != IntPtr.Zero)
                {
                    delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, void> handler = &MagnifyWithEvent;
                    // "v@:@": returns void, takes self, _cmd, NSEvent*
                    class_addMethod(contentViewClass, sel_registerName("magnifyWithEvent:"), (IntPtr)handler, "v@:@");
                }

                initialized = true;
            }
            catch (Exception ex)
            {
                Log.Warn.Write(ErrorSystemType.Application, "Unable to set up the trackpad support: " + ex.Message);
            }
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
        static void MagnifyWithEvent(IntPtr self, IntPtr selector, IntPtr nsEvent)
        {
            try
            {
                if (nsEvent != IntPtr.Zero)
                    magnifyHandler?.Invoke((float)SendDouble(nsEvent, selMagnification));
            }
            catch
            {
                // exceptions must not leave a native callback
            }
        }

        /// <summary>
        /// Checks if the scroll event which is currently handled comes from a trackpad
        /// (or another device with precise deltas). Then the deltas are given in points.
        /// </summary>
        public static bool TryGetPreciseScroll(out float deltaX, out float deltaY)
        {
            deltaX = 0.0f;
            deltaY = 0.0f;

            if (!initialized || application == IntPtr.Zero)
                return false;

            try
            {
                var currentEvent = SendIntPtr(application, selCurrentEvent);

                if (currentEvent == IntPtr.Zero || SendULong(currentEvent, selType) != NSEventTypeScrollWheel)
                    return false;

                if (SendByte(currentEvent, selHasPreciseScrollingDeltas) == 0)
                    return false;

                deltaX = (float)SendDouble(currentEvent, selScrollingDeltaX);
                deltaY = (float)SendDouble(currentEvent, selScrollingDeltaY);

                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}

using System;
using System.Runtime.InteropServices;
using Silk.NET.Window;

namespace Freeserf
{
    /// <summary>
    /// The real state of the mouse buttons on macOS. A button release can get lost
    /// (e.g. when the window changes to or from fullscreen while a button is pressed),
    /// so the tracked state of the window may say a button is pressed while it is not.
    /// </summary>
    static class MacMouse
    {
        const string ObjCLibrary = "/usr/lib/libobjc.A.dylib";

        [DllImport(ObjCLibrary)]
        static extern IntPtr objc_getClass(string name);

        [DllImport(ObjCLibrary)]
        static extern IntPtr sel_registerName(string name);

        [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
        static extern ulong SendULong(IntPtr receiver, IntPtr selector);

        static bool initialized = false;
        static IntPtr eventClass = IntPtr.Zero;
        static IntPtr selPressedMouseButtons = IntPtr.Zero;

        /// <summary>
        /// The pressed buttons as the system sees them, or null if unknown (not macOS).
        /// </summary>
        public static MouseButtons? PressedButtons()
        {
            if (!OperatingSystem.IsMacOS())
                return null;

            try
            {
                if (!initialized)
                {
                    initialized = true;
                    eventClass = objc_getClass("NSEvent");
                    selPressedMouseButtons = sel_registerName("pressedMouseButtons");
                }

                if (eventClass == IntPtr.Zero)
                    return null;

                // bit 0: left, bit 1: right, bit 2: middle (other)
                ulong mask = SendULong(eventClass, selPressedMouseButtons);
                var buttons = MouseButtons.None;

                if ((mask & 1) != 0)
                    buttons |= MouseButtons.Left;
                if ((mask & 2) != 0)
                    buttons |= MouseButtons.Right;
                if ((mask & 4) != 0)
                    buttons |= MouseButtons.Middle;

                return buttons;
            }
            catch
            {
                eventClass = IntPtr.Zero;
                return null;
            }
        }
    }
}

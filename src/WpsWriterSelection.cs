using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using Microsoft.CSharp.RuntimeBinder;

namespace WordAss
{
    internal static class WpsWriterSelection
    {
        public static string Read(IntPtr sourceWindow, IntPtr pressedControl, Point start, Point end)
        {
            object window = null, selection = null;
            try
            {
                using (var source = Process.GetProcessById((int)Selection.ProcessId(sourceWindow)))
                    if (!string.Equals(source.ProcessName, "wps", StringComparison.OrdinalIgnoreCase)) return null;

                // Ask the editor under the gesture, including when multiple Writer processes are running.
                window = EditorWindow(sourceWindow, pressedControl);
                if (window == null) return null;
                var document = new IntPtr((int)((dynamic)window).Hwnd);
                if (!IsWindowVisible(document) || Selection.RootWindow(document) != sourceWindow) return null;

                selection = ((dynamic)window).Selection;
                int first = ((dynamic)selection).Start;
                int last = ((dynamic)selection).End;
                if (last <= first) return null;
                if (!HitsSelection(window, start, first, last) && !HitsSelection(window, end, first, last)) return null;

                string text = ((dynamic)selection).Text;
                if (string.IsNullOrWhiteSpace(text)) return null;
                return text.Replace("\r\n", "\n").Replace('\r', '\n').Replace('\v', '\n').Replace('\a', '\t').Trim();
            }
            catch (COMException) { }
            catch (RuntimeBinderException) { }
            catch (InvalidOperationException) { }
            catch (ArgumentException) { }
            catch (Win32Exception) { }
            finally
            {
                Release(selection);
                Release(window);
            }
            return null;
        }

        private static object EditorWindow(IntPtr sourceWindow, IntPtr hit)
        {
            if (Selection.RootWindow(hit) != sourceWindow) return null;
            var name = new StringBuilder(64);
            while (hit != IntPtr.Zero && hit != sourceWindow)
            {
                GetClassName(hit, name, name.Capacity);
                if (name.ToString() == "_WwG")
                {
                    var dispatch = new Guid("00020400-0000-0000-C000-000000000046");
                    object window;
                    const uint nativeObjectModel = 0xfffffff0; // OBJID_NATIVEOM
                    return AccessibleObjectFromWindow(hit, nativeObjectModel, ref dispatch, out window) == 0 ? window : null;
                }
                hit = GetAncestor(hit, 1);
            }
            return null;
        }

        private static bool HitsSelection(object window, Point point, int first, int last)
        {
            object hit = null;
            try
            {
                hit = ((dynamic)window).RangeFromPoint((int)point.X, (int)point.Y);
                if (hit == null) return false;
                int offset = ((dynamic)hit).Start;
                return first <= offset && offset <= last;
            }
            // WPS can return a shape instead of a text range, or reject a point outside its page.
            catch (COMException) { return false; }
            catch (RuntimeBinderException) { return false; }
            finally { Release(hit); }
        }

        private static void Release(object value)
        {
            if (value != null && Marshal.IsComObject(value)) Marshal.ReleaseComObject(value);
        }

        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr window, uint flags);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder name, int capacity);
        [DllImport("oleacc.dll")] private static extern int AccessibleObjectFromWindow(IntPtr window, uint objectId, ref Guid iid, [MarshalAs(UnmanagedType.IDispatch)] out object result);
    }
}

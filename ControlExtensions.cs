using System;
using System.CodeDom.Compiler;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Design;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Media;
using System.Reflection;
using System.Resources;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using System.Windows.Forms.Design;
using System.Windows.Forms.VisualStyles;
using System.Xml;
using System.Xml.Serialization;
using Microsoft.Win32;
using TextAnalysisTool.NET.Plugin;
using TextAnalysisTool.NET.Properties;
using ToolBox;


namespace TextAnalysisTool.NET
{
	public static class ControlExtensions
	{
		public enum DeviceCap
		{
			VERTRES = 10,
			LOGPIXELSY = 90,
			DESKTOPVERTRES = 117
		}

		private const int WM_SETREDRAW = 11;

		private const int FALSE = 0;

		private const int TRUE = 1;

		[DllImport("user32.dll")]
		public static extern int SendMessage(IntPtr hWnd, int wMsg, int wParam, int lParam);

		[DllImport("gdi32.dll")]
		private static extern int GetDeviceCaps(IntPtr hdc, int nIndex);

		public static void SuspendRedraw(this Control control)
		{
			if (control.IsHandleCreated)
			{
				SendMessage(control.Handle, 11, 0, 0);
			}
		}

		public static void ResumeRedraw(this Control control)
		{
			if (control.IsHandleCreated)
			{
				SendMessage(control.Handle, 11, 1, 0);
			}
		}

		public static float GetDPIScalingFactor()
		{
			Graphics graphics = Graphics.FromHwnd(IntPtr.Zero);
			IntPtr hdc = graphics.GetHdc();
			GetDeviceCaps(hdc, 10);
			GetDeviceCaps(hdc, 117);
			int deviceCaps = GetDeviceCaps(hdc, 90);
			graphics.ReleaseHdc(hdc);
			graphics.Dispose();
			return (float)deviceCaps / 96f;
		}

		public static void RescaleForDPI(this Form form)
		{
			float dPIScalingFactor = GetDPIScalingFactor();
			if (dPIScalingFactor != 1f)
			{
				form.Scale(new SizeF(dPIScalingFactor, dPIScalingFactor));
			}
		}

		public static void RescaleForDPI(this ErrorProvider errorProvider)
		{
			float dPIScalingFactor = GetDPIScalingFactor();
			if (dPIScalingFactor != 1f)
			{
				errorProvider.Icon = new Icon(errorProvider.Icon, (int)((float)errorProvider.Icon.Width * dPIScalingFactor), (int)((float)errorProvider.Icon.Height * dPIScalingFactor));
			}
		}
	}
}

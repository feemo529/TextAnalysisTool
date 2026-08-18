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
	public static class ColorExtensions
	{
		public static string ToRgbString(this Color color)
		{
			return (0xFFFFFF & color.ToArgb()).ToString("x6", CultureInfo.InvariantCulture);
		}

		public static string ToNameOrRgbString(this Color color)
		{
			if (!color.IsKnownColor)
			{
				return color.ToRgbString();
			}
			return color.ToKnownColor().ToString();
		}

		public static string ToCssString(this Color color)
		{
			return (color.ToArgb() & 0xFFFFFF).ToString("x6");
		}
	}
}

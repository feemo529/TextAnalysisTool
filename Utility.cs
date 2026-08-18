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


namespace ToolBox
{
	internal static class Utility
	{
		public static void ThrowExceptionIf(bool condition, string exceptionMessage)
		{
			ThrowExceptionIf(condition, exceptionMessage, typeof(Exception));
		}

		public static void ThrowExceptionIf(bool condition, string exceptionMessage, Type exceptionType)
		{
			if (condition)
			{
				Type[] types = new Type[1] { typeof(string) };
				object[] parameters = new object[1] { exceptionMessage };
				throw (Exception)exceptionType.GetConstructor(types).Invoke(parameters);
			}
		}
	}
}

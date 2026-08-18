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
	internal class FontConverterNameAndSize : FontConverter
	{
		public override PropertyDescriptorCollection GetProperties(ITypeDescriptorContext context, object value, Attribute[] attributes)
		{
			PropertyDescriptorCollection properties = base.GetProperties(context, value, attributes);
			List<PropertyDescriptor> list = new List<PropertyDescriptor>();
			foreach (PropertyDescriptor item in properties)
			{
				if (item.Name != "Name" && item.Name != "Size")
				{
					list.Add(item);
				}
			}
			foreach (PropertyDescriptor item2 in list)
			{
				properties.Remove(item2);
			}
			return properties;
		}
	}
}

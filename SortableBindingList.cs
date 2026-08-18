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
	public class SortableBindingList<T> : BindingList<T>
	{
		private bool isSortedValue;

		private ListSortDirection sortDirectionValue;

		private PropertyDescriptor sortPropertyValue;

		protected override PropertyDescriptor SortPropertyCore => sortPropertyValue;

		protected override ListSortDirection SortDirectionCore => sortDirectionValue;

		protected override bool SupportsSortingCore => true;

		protected override bool IsSortedCore => isSortedValue;

		public SortableBindingList()
		{
		}

		public SortableBindingList(IList<T> list)
		{
			foreach (T item in list)
			{
				Add(item);
			}
		}

		protected override void ApplySortCore(PropertyDescriptor prop, ListSortDirection direction)
		{
			Type type = prop.PropertyType.GetInterface("IComparable");
			if (type == null && prop.PropertyType.IsValueType)
			{
				Type underlyingType = Nullable.GetUnderlyingType(prop.PropertyType);
				if (underlyingType != null)
				{
					type = underlyingType.GetInterface("IComparable");
				}
			}
			if (type != null)
			{
				sortPropertyValue = prop;
				sortDirectionValue = direction;
				IEnumerable<T> source = base.Items;
				source = ((direction != ListSortDirection.Ascending) ? source.OrderByDescending((T i) => prop.GetValue(i)) : source.OrderBy((T i) => prop.GetValue(i)));
				int num = 0;
				foreach (T item in source)
				{
					base.Items[num] = item;
					num++;
				}
				isSortedValue = true;
				OnListChanged(new ListChangedEventArgs(ListChangedType.Reset, -1));
				return;
			}
			throw new NotSupportedException("Cannot sort by " + prop.Name + ". This" + prop.PropertyType.ToString() + " does not implement IComparable");
		}
	}
}

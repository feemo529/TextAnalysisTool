using System;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;

namespace TextAnalysisTool.NET
{
	internal sealed class LogFilesAndFiltersPane : SplitContainer
	{
		private sealed class FilterFileNodeTag
		{
			public string FileName { get; }
			public FilterFileNodeTag(string fileName) { FileName = fileName; }
		}

		private sealed class FilterGroupNodeTag
		{
			public string FileName { get; }
			public string GroupName { get; }
			public FilterGroupNodeTag(string fileName, string groupName) { FileName = fileName; GroupName = groupName; }
		}

		private sealed class FilterGroupDefinition
		{
			public string Name { get; }
			public bool IsDefault { get; }
			public readonly List<Filter> Filters = new List<Filter>();
			public FilterGroupDefinition(string name, bool isDefault = false) { Name = name; IsDefault = isDefault; }
		}

		private sealed class FilterTreeItem
		{
			public string Text;
			public string ToolTip;
			public object Tag;
			public bool Expanded = true;
			public FilterTreeItem Parent;
			public readonly List<FilterTreeItem> Children = new List<FilterTreeItem>();
			public Rectangle Bounds;
			public int Level;
		}

		private sealed class LabelEditEventArgs : EventArgs
		{
			public FilterTreeItem Item { get; }
			public string Label { get; }
			public bool Cancel { get; set; }
			public LabelEditEventArgs(FilterTreeItem item, string label) { Item = item; Label = label; }
		}

		private sealed class TreeItemDropEventArgs : EventArgs
		{
			public FilterTreeItem Source { get; }
			public FilterTreeItem Target { get; }
			public TreeItemDropEventArgs(FilterTreeItem source, FilterTreeItem target) { Source = source; Target = target; }
		}

		private sealed class FilterTreeControl : ScrollableControl
		{
			private readonly List<FilterTreeItem> m_items = new List<FilterTreeItem>();
			private readonly List<FilterTreeItem> m_visibleItems = new List<FilterTreeItem>();
			private readonly int m_scale;
			private int m_updateDepth;
			private TextBox m_editor;
			private FilterTreeItem m_editItem;
			private FilterTreeItem m_dragItem;
			private Point m_dragStart;

			public event EventHandler SelectedChanged;
			public event EventHandler<MouseEventArgs> RightClicked;
			public event EventHandler ItemDoubleClicked;
			public event EventHandler<LabelEditEventArgs> LabelEditCommitted;
			public event EventHandler<TreeItemDropEventArgs> ItemDropped;
			public FilterTreeItem SelectedItem { get; private set; }
			public int ItemHeight { get; }

			public FilterTreeControl()
			{
				m_scale = Math.Max(1, (int)Math.Round(ControlExtensions.GetDPIScalingFactor()));
				ItemHeight = 32 * m_scale;
				Dock = DockStyle.Fill;
				BackColor = Color.White;
				TabStop = true;
				AutoScroll = true;
				AllowDrop = true;
				SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
				UpdateStyles();
			}

			public void BeginUpdate() { m_updateDepth++; }
			public void EndUpdate()
			{
				if (m_updateDepth > 0) m_updateDepth--;
				if (m_updateDepth == 0) { RebuildLayout(); Invalidate(); }
			}
			public void Clear()
			{
				m_items.Clear();
				SelectedItem = null;
				RebuildLayoutIfReady();
			}
			public void Add(FilterTreeItem item)
			{
				if (item != null) { item.Parent = null; m_items.Add(item); }
				RebuildLayoutIfReady();
			}
			public Dictionary<string, bool> GetExpansionStates()
			{
				Dictionary<string, bool> states = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
				foreach (FilterTreeItem item in m_items)
					CollectExpansionStates(item, states);
				return states;
			}
			private void CollectExpansionStates(FilterTreeItem item, Dictionary<string, bool> states)
			{
				if (item.Tag is FilterFileNodeTag tag)
					states[tag.FileName ?? string.Empty] = item.Expanded;
				else if (item.Tag is FilterGroupNodeTag groupTag)
					states[GetGroupKey(groupTag.FileName, groupTag.GroupName)] = item.Expanded;
				foreach (FilterTreeItem child in item.Children)
					CollectExpansionStates(child, states);
			}
			private static string GetGroupKey(string fileName, string groupName) { return "group:" + (fileName ?? string.Empty) + "|" + groupName; }
			public void Select(FilterTreeItem item, bool notify)
			{
				if (item == null) return;
				if (!ReferenceEquals(SelectedItem, item))
				{
					SelectedItem = item;
					EnsureVisible(item);
					Invalidate();
					if (notify) SelectedChanged?.Invoke(this, EventArgs.Empty);
				}
			}
			public void BeginEdit(FilterTreeItem item)
			{
				if (item == null || !(item.Tag is FilterFileNodeTag tag) || string.IsNullOrEmpty(tag.FileName) || m_editor != null) return;
				Select(item, true);
				Rectangle row = GetControlBounds(item);
				int textX = GetTextX(item.Level);
				m_editItem = item;
				m_editor = new TextBox
				{
					BorderStyle = BorderStyle.FixedSingle,
					Font = Font,
					Text = item.Text,
					Bounds = new Rectangle(textX, row.Top + 3 * m_scale, Math.Max(80 * m_scale, ClientSize.Width - textX - 8 * m_scale), ItemHeight - 6 * m_scale)
				};
				m_editor.KeyDown += Editor_KeyDown;
				m_editor.LostFocus += Editor_LostFocus;
				Controls.Add(m_editor);
				m_editor.BringToFront();
				m_editor.Focus();
				m_editor.SelectAll();
			}

			protected override void OnResize(EventArgs e) { base.OnResize(e); RebuildLayoutIfReady(); }
			protected override void OnPaint(PaintEventArgs e)
			{
				base.OnPaint(e);
				e.Graphics.Clear(BackColor);
				e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
				e.Graphics.TranslateTransform(0, -AutoScrollPosition.Y);
				int y = 0;
				foreach (FilterTreeItem item in m_items) DrawItem(e.Graphics, item, 0, ref y);
			}

			private void DrawItem(Graphics graphics, FilterTreeItem item, int level, ref int y)
			{
				item.Level = level;
				bool selected = ReferenceEquals(item, SelectedItem);
				if (selected)
					using (SolidBrush brush = new SolidBrush(Color.FromArgb(230, 242, 255)))
						graphics.FillRectangle(brush, new Rectangle(0, y, ClientSize.Width, ItemHeight));
				int textX = GetTextX(level);
				if (item.Children.Count > 0)
				{
					int centerX = textX - 8 * m_scale;
					int centerY = y + ItemHeight / 2;
					using (Pen pen = new Pen(selected ? Color.FromArgb(22, 119, 255) : Color.FromArgb(45, 45, 45), 1.8f * m_scale))
					{
						pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
						pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
						if (item.Expanded)
							graphics.DrawLines(pen, new[] { new Point(centerX - 3 * m_scale, centerY - m_scale), new Point(centerX, centerY + 2 * m_scale), new Point(centerX + 3 * m_scale, centerY - m_scale) });
						else
							graphics.DrawLines(pen, new[] { new Point(centerX - m_scale, centerY - 3 * m_scale), new Point(centerX + 2 * m_scale, centerY), new Point(centerX - m_scale, centerY + 3 * m_scale) });
					}
				}
				Color textColor = selected ? Color.FromArgb(22, 119, 255) : Color.FromArgb(35, 35, 35);
				using (SolidBrush brush = new SolidBrush(textColor))
					graphics.DrawString(item.Text ?? string.Empty, Font, brush, textX, y + (ItemHeight - Font.Height) / 2f);
				y += ItemHeight;
				if (item.Expanded)
					foreach (FilterTreeItem child in item.Children) DrawItem(graphics, child, level + 1, ref y);
			}

			protected override void OnMouseDown(MouseEventArgs e)
			{
				base.OnMouseDown(e);
				Focus();
				FilterTreeItem item = HitTest(e.Location);
				if (item == null) return;
				if (e.Button == MouseButtons.Right)
				{
					Trace.WriteLine($"[Tree] RightMouseDown item='{item.Text}', tag='{item.Tag?.GetType().Name ?? "null"}'");
					// A context click should select the node without changing the active
					// filter file (which would rebuild the tree before the menu opens).
					Select(item, false);
					return;
				}
				if (e.Button == MouseButtons.Left && item.Children.Count > 0 && e.X >= GetTextX(item.Level) - 20 * m_scale && e.X <= GetTextX(item.Level))
				{
					item.Expanded = !item.Expanded;
					RebuildLayout();
					Invalidate();
				}
				Select(item, true);
				if (e.Button == MouseButtons.Left)
				{
					m_dragItem = item.Tag is Filter ? item : null;
					m_dragStart = e.Location;
				}
			}
			protected override void OnMouseMove(MouseEventArgs e)
			{
				base.OnMouseMove(e);
				if (m_dragItem == null || e.Button != MouseButtons.Left) return;
				Size dragSize = SystemInformation.DragSize;
				if (Math.Abs(e.X - m_dragStart.X) < dragSize.Width / 2 && Math.Abs(e.Y - m_dragStart.Y) < dragSize.Height / 2) return;
				FilterTreeItem item = m_dragItem;
				m_dragItem = null;
				DoDragDrop(item, DragDropEffects.Move);
			}
			protected override void OnDragEnter(DragEventArgs drgevent)
			{
				base.OnDragEnter(drgevent);
				drgevent.Effect = GetDropTarget(drgevent) != null ? DragDropEffects.Move : DragDropEffects.None;
			}
			protected override void OnDragOver(DragEventArgs drgevent)
			{
				base.OnDragOver(drgevent);
				drgevent.Effect = GetDropTarget(drgevent) != null ? DragDropEffects.Move : DragDropEffects.None;
			}
			protected override void OnDragDrop(DragEventArgs drgevent)
			{
				base.OnDragDrop(drgevent);
				FilterTreeItem source = drgevent.Data.GetData(typeof(FilterTreeItem)) as FilterTreeItem;
				FilterTreeItem target = GetDropTarget(drgevent);
				if (source != null && target != null) ItemDropped?.Invoke(this, new TreeItemDropEventArgs(source, target));
			}
			private FilterTreeItem GetDropTarget(DragEventArgs e)
			{
				Point point = PointToClient(new Point(e.X, e.Y));
				FilterTreeItem target = HitTest(point);
				FilterTreeItem source = e.Data.GetData(typeof(FilterTreeItem)) as FilterTreeItem;
				return source?.Tag is Filter && target?.Tag is FilterGroupNodeTag ? target : null;
			}
			protected override void OnMouseUp(MouseEventArgs e)
			{
				base.OnMouseUp(e);
				if (e.Button == MouseButtons.Right)
				{
					FilterTreeItem item = HitTest(e.Location);
					Trace.WriteLine($"[Tree] RightMouseUp item='{item?.Text ?? "null"}', tag='{item?.Tag?.GetType().Name ?? "null"}', raising={item != null}");
					if (item != null) RightClicked?.Invoke(this, e);
				}
			}
			protected override void OnMouseDoubleClick(MouseEventArgs e)
			{
				base.OnMouseDoubleClick(e);
				FilterTreeItem item = HitTest(e.Location);
				if (item != null) ItemDoubleClicked?.Invoke(item, EventArgs.Empty);
			}
			protected override bool IsInputKey(Keys keyData) { return keyData == Keys.Left || keyData == Keys.Right || base.IsInputKey(keyData); }
			protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
			{
				if (keyData == Keys.F2 && SelectedItem != null) { BeginEdit(SelectedItem); return true; }
				if (SelectedItem != null && (keyData == Keys.Left || keyData == Keys.Right))
				{
					if (keyData == Keys.Left && SelectedItem.Expanded && SelectedItem.Children.Count > 0) SelectedItem.Expanded = false;
					else if (keyData == Keys.Right && !SelectedItem.Expanded && SelectedItem.Children.Count > 0) SelectedItem.Expanded = true;
					RebuildLayout(); Invalidate(); return true;
				}
				return base.ProcessCmdKey(ref msg, keyData);
			}

			private void Editor_KeyDown(object sender, KeyEventArgs e)
			{
				if (e.KeyCode == Keys.Enter) { CommitEdit(); e.Handled = true; }
				else if (e.KeyCode == Keys.Escape) { CancelEdit(); e.Handled = true; }
			}
			private void Editor_LostFocus(object sender, EventArgs e) { CommitEdit(); }
			private void CommitEdit()
			{
				if (m_editor == null || m_editItem == null) return;
				FilterTreeItem item = m_editItem;
				string label = m_editor.Text.Trim();
				RemoveEditor();
				if (label.Length == 0) return;
				LabelEditEventArgs args = new LabelEditEventArgs(item, label);
				LabelEditCommitted?.Invoke(this, args);
				if (!args.Cancel) { item.Text = label; Invalidate(); }
			}
			private void CancelEdit() { RemoveEditor(); Invalidate(); }
			private void RemoveEditor()
			{
				if (m_editor == null) return;
				m_editor.KeyDown -= Editor_KeyDown;
				m_editor.LostFocus -= Editor_LostFocus;
				Controls.Remove(m_editor);
				m_editor.Dispose();
				m_editor = null;
				m_editItem = null;
			}

			private FilterTreeItem HitTest(Point point)
			{
				int contentY = point.Y - AutoScrollPosition.Y;
				foreach (FilterTreeItem item in m_visibleItems)
					if (item.Bounds.Contains(point.X, contentY)) return item;
				return null;
			}
			private Rectangle GetControlBounds(FilterTreeItem item) { return new Rectangle(item.Bounds.X, item.Bounds.Y + AutoScrollPosition.Y, item.Bounds.Width, item.Bounds.Height); }
			private int GetTextX(int level) { return 30 * m_scale + level * 12 * m_scale; }
			private void EnsureVisible(FilterTreeItem item)
			{
				Rectangle bounds = GetControlBounds(item);
				if (bounds.Top < 0) AutoScrollPosition = new Point(0, item.Bounds.Top);
				else if (bounds.Bottom > ClientSize.Height) AutoScrollPosition = new Point(0, item.Bounds.Bottom - ClientSize.Height);
			}
			private void RebuildLayoutIfReady() { if (m_updateDepth == 0) { RebuildLayout(); Invalidate(); } }
			private void RebuildLayout()
			{
				int count = CountVisible(m_items);
				AutoScrollMinSize = new Size(0, Math.Max(ClientSize.Height, count * ItemHeight));
				m_visibleItems.Clear();
				int y = 0;
				foreach (FilterTreeItem item in m_items) LayoutItem(item, 0, ref y);
				if (m_editor != null && m_editItem != null)
					m_editor.Bounds = new Rectangle(GetTextX(m_editItem.Level), GetControlBounds(m_editItem).Top + 3 * m_scale, Math.Max(80 * m_scale, ClientSize.Width - GetTextX(m_editItem.Level) - 8 * m_scale), ItemHeight - 6 * m_scale);
			}
			private void LayoutItem(FilterTreeItem item, int level, ref int y)
			{
				item.Level = level;
				item.Bounds = new Rectangle(0, y, Math.Max(ClientSize.Width, AutoScrollMinSize.Width), ItemHeight);
				m_visibleItems.Add(item);
				y += ItemHeight;
				if (item.Expanded)
					foreach (FilterTreeItem child in item.Children) LayoutItem(child, level + 1, ref y);
			}
			private int CountVisible(IEnumerable<FilterTreeItem> items)
			{
				int count = 0;
				foreach (FilterTreeItem item in items) { count++; if (item.Expanded) count += CountVisible(item.Children); }
				return count;
			}
		}

		private readonly CTextAnalysisTool m_textAnalysisTool;
		private readonly FilterCollectionDisplay m_filterDisplay;
		private readonly FilterTreeControl m_treeControl;
		private readonly ContextMenuStrip m_logFileMenu;
		private readonly Action m_addFilterFile;
		private readonly Dictionary<string, List<FilterGroupDefinition>> m_filterGroups = new Dictionary<string, List<FilterGroupDefinition>>(StringComparer.OrdinalIgnoreCase);
		private readonly ToolStripMenuItem m_addFilterFileMenuItem;
		private readonly ToolStripMenuItem m_addGroupMenuItem;
		private readonly ToolStripMenuItem m_moveToGroupMenuItem;
		private string m_selectedGroupFileName;
		private string m_selectedGroupName;
		private HashSet<Filter> m_selectedGroupKnownFilters;
		private bool m_initialSplitterPositionApplied;
		private bool m_refreshingTree;

		public LogFilesAndFiltersPane(CTextAnalysisTool textAnalysisTool, FilterCollectionDisplay filterDisplay, Action addFilterFile)
		{
			m_textAnalysisTool = textAnalysisTool;
			m_filterDisplay = filterDisplay;
			m_addFilterFile = addFilterFile;
			Dock = DockStyle.Fill;
			Orientation = Orientation.Horizontal;
			Panel1MinSize = 90;
			Panel2MinSize = 90;
			SplitterWidth = Math.Max(4, (int)(4f * ControlExtensions.GetDPIScalingFactor()));
			Panel headerPanel = new Panel { Dock = DockStyle.Top, Height = (int)(30f * ControlExtensions.GetDPIScalingFactor()), BorderStyle = BorderStyle.FixedSingle };
			Label header = new Label { AutoSize = false, Dock = DockStyle.Fill, Text = "Log Files && Filters", TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding((int)(10f * ControlExtensions.GetDPIScalingFactor()), 0, 0, 0), Font = new Font(SystemFonts.MessageBoxFont, FontStyle.Regular) };
			headerPanel.Controls.Add(header);

			m_treeControl = new FilterTreeControl();
			m_treeControl.SelectedChanged += TreeControl_SelectedChanged;
			m_treeControl.RightClicked += TreeControl_RightClicked;
			m_treeControl.ItemDropped += TreeControl_ItemDropped;
			m_treeControl.ItemDoubleClicked += TreeControl_ItemDoubleClicked;
			m_treeControl.LabelEditCommitted += TreeControl_LabelEditCommitted;
			m_logFileMenu = new ContextMenuStrip();
			m_addFilterFileMenuItem = new ToolStripMenuItem("Add Filter File...", null, AddFilterFile_Click);
			m_addGroupMenuItem = new ToolStripMenuItem("Add group...", null, AddGroup_Click);
			m_moveToGroupMenuItem = new ToolStripMenuItem("Move to group");
			m_logFileMenu.Opening += LogFileMenu_Opening;
			Panel1.Controls.Add(m_treeControl);
			Panel1.Controls.Add(headerPanel);
			m_filterDisplay.Dock = DockStyle.Fill;
			Panel2.Controls.Add(m_filterDisplay);
			m_textAnalysisTool.DisplaySourcesChanged += TextAnalysisTool_DisplaySourcesChanged;
			Disposed += LogFilesAndFiltersPane_Disposed;
			RefreshTree();
		}

		protected override void OnLayout(LayoutEventArgs e)
		{
			base.OnLayout(e);
			if (!m_initialSplitterPositionApplied && ClientSize.Height >= Panel1MinSize + Panel2MinSize + SplitterWidth)
			{
				SplitterDistance = (ClientSize.Height - SplitterWidth) / 2;
				m_initialSplitterPositionApplied = true;
			}
		}
		private void TextAnalysisTool_DisplaySourcesChanged(object sender, EventArgs e) { if (!IsDisposed) RefreshTree(); }
		private void LogFilesAndFiltersPane_Disposed(object sender, EventArgs e) { m_textAnalysisTool.DisplaySourcesChanged -= TextAnalysisTool_DisplaySourcesChanged; }

		private void RefreshTree()
		{
			m_refreshingTree = true;
			Dictionary<string, bool> expansionStates = m_treeControl.GetExpansionStates();
			m_treeControl.BeginUpdate();
			try
			{
				m_treeControl.Clear();
				AssignNewFiltersToSelectedGroup();
				FilterTreeItem logFileItem = new FilterTreeItem { Text = m_textAnalysisTool.LineSourceDisplayName, ToolTip = m_textAnalysisTool.LineSourceDisplayName };
				if (m_textAnalysisTool.FilterFileNames.Count == 0) AddFilterFileNode(logFileItem, null, "Filters (not saved)");
				else foreach (string filterFileName in m_textAnalysisTool.FilterFileNames) AddFilterFileNode(logFileItem, filterFileName, System.IO.Path.GetFileName(filterFileName));
				logFileItem.Expanded = true;
				m_treeControl.Add(logFileItem);
				foreach (FilterTreeItem child in logFileItem.Children)
				{
					child.Expanded = true;
					if (child.Tag is FilterFileNodeTag tag)
					{
						bool expanded;
						if (expansionStates.TryGetValue(tag.FileName ?? string.Empty, out expanded)) child.Expanded = expanded;
						foreach (FilterTreeItem groupItem in child.Children)
							if (groupItem.Tag is FilterGroupNodeTag groupTag && expansionStates.TryGetValue("group:" + (groupTag.FileName ?? string.Empty) + "|" + groupTag.GroupName, out expanded)) groupItem.Expanded = expanded;
						if (m_selectedGroupName != null && string.Equals(tag.FileName, m_selectedGroupFileName, StringComparison.OrdinalIgnoreCase))
						{
							foreach (FilterTreeItem groupItem in child.Children)
								if (groupItem.Tag is FilterGroupNodeTag groupTag && string.Equals(groupTag.GroupName, m_selectedGroupName, StringComparison.OrdinalIgnoreCase))
								{
									m_treeControl.Select(groupItem, false);
									SetGroupFilterSubset(groupItem);
								}
						}
						else if (string.Equals(tag.FileName, m_textAnalysisTool.FilterFileName, StringComparison.OrdinalIgnoreCase)) m_treeControl.Select(child, false);
					}
				}
			}
			finally { m_treeControl.EndUpdate(); m_refreshingTree = false; }
		}

		private void AddFilterFileNode(FilterTreeItem logFileItem, string filterFileName, string text)
		{
			FilterTreeItem filterFileItem = new FilterTreeItem { Text = text, Tag = new FilterFileNodeTag(filterFileName), ToolTip = filterFileName ?? text, Parent = logFileItem };
			IList<Filter> fileFilters = m_textAnalysisTool.GetFiltersForFile(filterFileName);
			List<FilterGroupDefinition> groups = GetGroups(filterFileName, false);
			HashSet<Filter> groupedFilters = new HashSet<Filter>();
			if (groups != null)
				foreach (FilterGroupDefinition group in groups)
					foreach (Filter filter in group.Filters)
						groupedFilters.Add(filter);
			FilterTreeItem defaultGroupItem = new FilterTreeItem { Text = "Default", Tag = new FilterGroupNodeTag(filterFileName, "Default"), Parent = filterFileItem };
			foreach (Filter filter in fileFilters)
			{
				if (groupedFilters.Contains(filter)) continue;
				string filterName = string.IsNullOrWhiteSpace(filter.Description) ? filter.FilterPattern : filter.Description;
				defaultGroupItem.Children.Add(new FilterTreeItem { Text = filterName, Tag = filter, ToolTip = filter.FilterPattern, Parent = defaultGroupItem });
			}
			filterFileItem.Children.Add(defaultGroupItem);
			if (groups != null)
				foreach (FilterGroupDefinition group in groups)
				{
					FilterTreeItem groupItem = new FilterTreeItem { Text = group.Name, Tag = new FilterGroupNodeTag(filterFileName, group.Name), Parent = filterFileItem };
					foreach (Filter filter in group.Filters)
					{
						if (!fileFilters.Contains(filter)) continue;
						string filterName = string.IsNullOrWhiteSpace(filter.Description) ? filter.FilterPattern : filter.Description;
						groupItem.Children.Add(new FilterTreeItem { Text = filterName, Tag = filter, ToolTip = filter.FilterPattern, Parent = groupItem });
					}
					groupItem.Expanded = true;
					filterFileItem.Children.Add(groupItem);
				}
			logFileItem.Children.Add(filterFileItem);
		}

		private List<FilterGroupDefinition> GetGroups(string filterFileName, bool create)
		{
			string key = filterFileName ?? string.Empty;
			List<FilterGroupDefinition> groups;
			if (!m_filterGroups.TryGetValue(key, out groups) && create)
			{
				groups = new List<FilterGroupDefinition>();
				m_filterGroups[key] = groups;
			}
			return groups;
		}

		private void AssignNewFiltersToSelectedGroup()
		{
			if (m_selectedGroupName == null || m_selectedGroupKnownFilters == null) return;
			IList<Filter> currentFilters = m_textAnalysisTool.GetFiltersForFile(m_selectedGroupFileName);
			List<FilterGroupDefinition> groups = GetGroups(m_selectedGroupFileName, false);
			FilterGroupDefinition target = groups?.FirstOrDefault(group => string.Equals(group.Name, m_selectedGroupName, StringComparison.OrdinalIgnoreCase));
			if (target != null)
			{
				foreach (Filter filter in currentFilters)
				{
					if (m_selectedGroupKnownFilters.Contains(filter)) continue;
					foreach (FilterGroupDefinition group in groups) group.Filters.Remove(filter);
					if (!target.Filters.Contains(filter)) target.Filters.Add(filter);
				}
			}
			m_selectedGroupKnownFilters = new HashSet<Filter>(currentFilters);
		}

		private void SetGroupFilterSubset(FilterTreeItem groupItem)
		{
			List<Filter> filters = new List<Filter>();
			foreach (FilterTreeItem child in groupItem.Children)
				if (child.Tag is Filter filter) filters.Add(filter);
			m_filterDisplay.SetFilterSubset(filters);
		}

		private void TreeControl_SelectedChanged(object sender, EventArgs e)
		{
			if (m_refreshingTree || m_treeControl.SelectedItem == null) return;
			if (m_treeControl.SelectedItem.Tag is FilterFileNodeTag filterFile)
			{
				m_selectedGroupFileName = null;
				m_selectedGroupName = null;
				m_selectedGroupKnownFilters = null;
				m_filterDisplay.ClearFilterSubset();
				m_textAnalysisTool.SetActiveFilterFile(filterFile.FileName);
			}
			else if (m_treeControl.SelectedItem.Tag is FilterGroupNodeTag)
			{
				FilterGroupNodeTag groupTag = (FilterGroupNodeTag)m_treeControl.SelectedItem.Tag;
				m_selectedGroupFileName = groupTag.FileName;
				m_selectedGroupName = groupTag.GroupName;
				m_selectedGroupKnownFilters = new HashSet<Filter>(m_textAnalysisTool.GetFiltersForFile(groupTag.FileName));
				SetGroupFilterSubset(m_treeControl.SelectedItem);
			}
			else if (m_treeControl.SelectedItem.Tag is Filter filter)
			{
				m_selectedGroupFileName = null;
				m_selectedGroupName = null;
				m_selectedGroupKnownFilters = null;
				m_filterDisplay.ClearFilterSubset();
				m_textAnalysisTool.SetActiveFilterFile(filter.FilterFileName);
			}
			else
			{
				m_selectedGroupFileName = null;
				m_selectedGroupName = null;
				m_selectedGroupKnownFilters = null;
				m_filterDisplay.ClearFilterSubset();
			}
		}
		private void TreeControl_ItemDoubleClicked(object sender, EventArgs e)
		{
			FilterTreeItem item = (FilterTreeItem)sender;
			if (item.Tag is Filter filter) m_filterDisplay.SelectFilter(filter);
			else if (item.Tag is FilterFileNodeTag) m_treeControl.BeginEdit(item);
		}
		private void TreeControl_ItemDropped(object sender, TreeItemDropEventArgs e)
		{
			Filter filter = e.Source.Tag as Filter;
			FilterGroupNodeTag targetTag = e.Target.Tag as FilterGroupNodeTag;
			if (filter == null || targetTag == null || !string.Equals(filter.FilterFileName, targetTag.FileName, StringComparison.OrdinalIgnoreCase)) return;
			List<FilterGroupDefinition> groups = GetGroups(filter.FilterFileName, true);
			foreach (FilterGroupDefinition group in groups) group.Filters.Remove(filter);
			if (!string.Equals(targetTag.GroupName, "Default", StringComparison.OrdinalIgnoreCase))
			{
				FilterGroupDefinition target = groups.FirstOrDefault(group => string.Equals(group.Name, targetTag.GroupName, StringComparison.OrdinalIgnoreCase));
				if (target != null) target.Filters.Add(filter);
			}
			RefreshTree();
		}
		private void TreeControl_LabelEditCommitted(object sender, LabelEditEventArgs e)
		{
			if (!(e.Item.Tag is FilterFileNodeTag tag) || !m_textAnalysisTool.RenameFilterFile(tag.FileName, e.Label))
			{
				e.Cancel = true;
				return;
			}
			List<FilterGroupDefinition> groups = GetGroups(tag.FileName, false);
			if (groups != null)
			{
				m_filterGroups.Remove(tag.FileName ?? string.Empty);
				string newFileName = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(tag.FileName) ?? string.Empty, e.Label);
				m_filterGroups[newFileName] = groups;
				RefreshTree();
			}
		}
		private void TreeControl_RightClicked(object sender, MouseEventArgs e)
		{
			Trace.WriteLine($"[Tree] TreeControl_RightClicked selected='{m_treeControl.SelectedItem?.Text ?? "null"}', tag='{m_treeControl.SelectedItem?.Tag?.GetType().Name ?? "null"}'");
			m_logFileMenu.Show(m_treeControl, e.Location);
		}

		private void LogFileMenu_Opening(object sender, System.ComponentModel.CancelEventArgs e)
		{
			FilterTreeItem item = m_treeControl.SelectedItem;
			bool isRoot = item != null && item.Parent == null;
			bool isFilterFile = item != null && item.Tag is FilterFileNodeTag;
			bool isFilter = item != null && item.Tag is Filter;
			m_logFileMenu.Items.Clear();
			m_addFilterFileMenuItem.Visible = true;
			m_addGroupMenuItem.Visible = true;
			m_moveToGroupMenuItem.Visible = true;
			m_moveToGroupMenuItem.DropDownItems.Clear();
			if (isFilter)
			{
				Filter filter = (Filter)item.Tag;
				List<FilterGroupDefinition> groups = GetGroups(filter.FilterFileName, false);
				FilterGroupDefinition defaultGroup = new FilterGroupDefinition("Default", true);
				ToolStripMenuItem defaultGroupItem = new ToolStripMenuItem(defaultGroup.Name) { Tag = defaultGroup };
				defaultGroupItem.Click += MoveToGroup_Click;
				m_moveToGroupMenuItem.DropDownItems.Add(defaultGroupItem);
				if (groups != null)
				foreach (FilterGroupDefinition group in groups)
				{
					ToolStripMenuItem groupItem = new ToolStripMenuItem(group.Name) { Tag = group };
					groupItem.Click += MoveToGroup_Click;
					m_moveToGroupMenuItem.DropDownItems.Add(groupItem);
				}
			}
			if (isRoot) m_logFileMenu.Items.Add(m_addFilterFileMenuItem);
			else if (isFilterFile) m_logFileMenu.Items.Add(m_addGroupMenuItem);
			else if (isFilter && m_moveToGroupMenuItem.DropDownItems.Count > 0) m_logFileMenu.Items.Add(m_moveToGroupMenuItem);
			else e.Cancel = true;
			Trace.WriteLine($"[Tree] LogFileMenu_Opening item='{item?.Text ?? "null"}', tag='{item?.Tag?.GetType().Name ?? "null"}', menuItems={m_logFileMenu.Items.Count}, cancel={e.Cancel}");
		}

		private void AddGroup_Click(object sender, EventArgs e)
		{
			FilterTreeItem item = m_treeControl.SelectedItem;
			Trace.WriteLine($"[Tree] AddGroup_Click entered selected='{item?.Text ?? "null"}', tag='{item?.Tag?.GetType().Name ?? "null"}'");
			if (!(item?.Tag is FilterFileNodeTag tag))
			{
				Trace.WriteLine("[Tree] AddGroup_Click ignored: selected item is not a FilterFileNodeTag");
				return;
			}
			string groupName = PromptForText("Add group", "Group name:", "New group");
			Trace.WriteLine($"[Tree] AddGroup_Click prompt result='{groupName ?? "<cancel>"}'");
			if (string.IsNullOrWhiteSpace(groupName) || string.Equals(groupName, "Default", StringComparison.OrdinalIgnoreCase)) return;
			List<FilterGroupDefinition> groups = GetGroups(tag.FileName, true);
			foreach (FilterGroupDefinition group in groups)
				if (string.Equals(group.Name, groupName, StringComparison.OrdinalIgnoreCase))
				{
					Trace.WriteLine($"[Tree] AddGroup_Click ignored: duplicate group='{groupName}'");
					return;
				}
			groups.Add(new FilterGroupDefinition(groupName));
			Trace.WriteLine($"[Tree] AddGroup_Click created group='{groupName}', file='{tag.FileName}'");
			RefreshTree();
		}

		private void MoveToGroup_Click(object sender, EventArgs e)
		{
			FilterTreeItem item = m_treeControl.SelectedItem;
			Filter filter = item?.Tag as Filter;
			FilterGroupDefinition target = (sender as ToolStripMenuItem)?.Tag as FilterGroupDefinition;
			if (filter == null || target == null) return;
			List<FilterGroupDefinition> groups = GetGroups(filter.FilterFileName, true);
			foreach (FilterGroupDefinition group in groups) group.Filters.Remove(filter);
			if (!target.IsDefault && !target.Filters.Contains(filter)) target.Filters.Add(filter);
			RefreshTree();
		}

		private static string PromptForText(string title, string caption, string initialValue)
		{
			using (Form dialog = new Form { Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, ClientSize = new Size(340, 110) })
			using (Label label = new Label { Text = caption, AutoSize = true, Location = new Point(12, 12) })
			using (TextBox textBox = new TextBox { Text = initialValue, Location = new Point(12, 36), Width = 316 })
			using (Button ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(172, 72), Width = 75 })
			using (Button cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(253, 72), Width = 75 })
			{
				dialog.Controls.Add(label);
				dialog.Controls.Add(textBox);
				dialog.Controls.Add(ok);
				dialog.Controls.Add(cancel);
				dialog.AcceptButton = ok;
				dialog.CancelButton = cancel;
				return dialog.ShowDialog() == DialogResult.OK ? textBox.Text.Trim() : null;
			}
		}
		private void AddFilterFile_Click(object sender, EventArgs e) { m_addFilterFile(); }
	}
}

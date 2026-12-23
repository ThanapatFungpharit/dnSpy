/*
    Copyright (C) 2014-2019 de4dot@gmail.com

    This file is part of dnSpy

    dnSpy is free software: you can redistribute it and/or modify
    it under the terms of the GNU General Public License as published by
    the Free Software Foundation, either version 3 of the License, or
    (at your option) any later version.

    dnSpy is distributed in the hope that it will be useful,
    but WITHOUT ANY WARRANTY; without even the implied warranty of
    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
    GNU General Public License for more details.

    You should have received a copy of the GNU General Public License
    along with dnSpy.  If not, see <http://www.gnu.org/licenses/>.
*/

using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace dnSpy.Avalonia.Controls {
	// The title and the close button of a document or tool tab
	sealed class TabHeader : StackPanel {
		readonly TextBlock title;

		public Button CloseButton { get; }

		public string? Title {
			get => title.Text;
			set => title.Text = value;
		}

		public TabHeader(string? text) {
			Orientation = Orientation.Horizontal;
			// Without a background, only the text can be clicked
			Background = Brushes.Transparent;
			title = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 300, TextTrimming = TextTrimming.CharacterEllipsis };
			var cross = new Path { Data = Geometry.Parse("M0,0 L8,8 M8,0 L0,8"), StrokeThickness = 1.3, Width = 8, Height = 8 };
			cross.Bind(Shape.StrokeProperty, cross.GetResourceObservable("TextBrush"));
			CloseButton = new Button { Classes = { "flat", "close" }, Content = cross, Focusable = false };
			global::Avalonia.Automation.AutomationProperties.SetName(CloseButton, "Close");
			ToolTip.SetTip(CloseButton, "Close");
			Children.Add(title);
			Children.Add(CloseButton);
		}
	}

	// A tab control whose tabs are always on one line. The mouse wheel scrolls them and a button that lists all
	// tabs is shown if there's not enough room. See Themes/Controls.axaml for the template.
	sealed class TabStripControl : TabControl {
		ScrollViewer? scroller;
		Button? allTabsButton;

		protected override void OnApplyTemplate(TemplateAppliedEventArgs e) {
			base.OnApplyTemplate(e);
			scroller = e.NameScope.Find<ScrollViewer>("PART_TabScroller");
			allTabsButton = e.NameScope.Find<Button>("PART_AllTabsButton");
			if (scroller is not null) {
				scroller.ScrollChanged += (s, e2) => UpdateAllTabsButton();
				scroller.SizeChanged += (s, e2) => ShowSelectedTab();
				scroller.AddHandler(PointerWheelChangedEvent, Scroller_PointerWheelChanged, RoutingStrategies.Tunnel);
			}
			if (allTabsButton is not null)
				allTabsButton.Click += (s, e2) => ShowAllTabsMenu(allTabsButton);
		}

		protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
			base.OnPropertyChanged(change);
			if (change.Property == SelectedItemProperty)
				ShowSelectedTab();
		}

		// The new tab or the new size hasn't been measured yet
		void ShowSelectedTab() => Dispatcher.UIThread.Post(() => (SelectedItem as TabItem)?.BringIntoView(), DispatcherPriority.Loaded);

		void Scroller_PointerWheelChanged(object? sender, PointerWheelEventArgs e) {
			if (scroller is null || scroller.Extent.Width <= scroller.Viewport.Width)
				return;
			var delta = Math.Abs(e.Delta.X) > Math.Abs(e.Delta.Y) ? e.Delta.X : e.Delta.Y;
			var x = Math.Clamp(scroller.Offset.X - delta * 60, 0, scroller.Extent.Width - scroller.Viewport.Width);
			scroller.Offset = new Vector(x, 0);
			e.Handled = true;
		}

		void UpdateAllTabsButton() {
			if (scroller is null || allTabsButton is null)
				return;
			// The button's own width is ignored or it could be shown and hidden forever
			var available = scroller.Viewport.Width + (allTabsButton.IsVisible ? allTabsButton.Bounds.Width : 0);
			allTabsButton.IsVisible = scroller.Extent.Width > available + 0.5;
		}

		void ShowAllTabsMenu(Button button) {
			var menu = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedRight };
			foreach (var tab in Items.OfType<TabItem>()) {
				// A text block since '_' in a string is an access key
				var item = new MenuItem { Header = new TextBlock { Text = (tab.Header as TabHeader)?.Title }, ToggleType = MenuItemToggleType.Radio, IsChecked = tab == SelectedItem };
				item.Click += (s, e) => SelectedItem = tab;
				menu.Items.Add(item);
			}
			menu.ShowAt(button);
		}
	}
}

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
using System.Collections.Generic;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using dnSpy.Avalonia.TreeNodes;

namespace dnSpy.Avalonia.Controls {
	// Shown above the code: back, forward and the path to the shown node, eg. module > namespace > type > method.
	// Clicking a part of the path shows it.
	sealed class LocationBar : Border {
		readonly Button backButton;
		readonly Button forwardButton;
		readonly DockPanel path;

		public event EventHandler? BackClicked;
		public event EventHandler? ForwardClicked;
		public event EventHandler<TreeNode>? NodeClicked;

		internal Button BackButton => backButton;
		internal Button ForwardButton => forwardButton;
		internal IReadOnlyList<TreeNode> PathNodes { get; private set; } = Array.Empty<TreeNode>();

		public LocationBar() {
			Height = 30;
			BorderThickness = new Thickness(0, 0, 0, 1);
			this.Bind(BorderBrushProperty, this.GetResourceObservable("LineBrush"));
			backButton = CreateArrowButton("M7,1 L2,6 L7,11", "Back (Alt+Left)");
			backButton.Click += (s, e) => BackClicked?.Invoke(this, EventArgs.Empty);
			forwardButton = CreateArrowButton("M2,1 L7,6 L2,11", "Forward (Alt+Right)");
			forwardButton.Click += (s, e) => ForwardClicked?.Invoke(this, EventArgs.Empty);
			path = new DockPanel { Margin = new Thickness(4, 0, 8, 0), ClipToBounds = true };
			var panel = new DockPanel { Margin = new Thickness(4, 0, 0, 0), Children = { backButton, forwardButton, path } };
			Child = panel;
		}

		static Path CreateArrow(string data, string brush, double thickness) {
			var arrow = new Path { Data = Geometry.Parse(data), StrokeThickness = thickness, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
			arrow.Bind(Shape.StrokeProperty, arrow.GetResourceObservable(brush));
			return arrow;
		}

		static Button CreateArrowButton(string data, string toolTip) {
			var button = new Button { Classes = { "flat" }, Content = CreateArrow(data, "TextBrush", 1.6), Width = 26, Height = 24, HorizontalContentAlignment = HorizontalAlignment.Center, Focusable = false };
			ToolTip.SetTip(button, toolTip);
			AutomationProperties.SetName(button, toolTip);
			DockPanel.SetDock(button, Dock.Left);
			return button;
		}

		public void Update(TreeNode? node, bool canGoBack, bool canGoForward) {
			backButton.IsEnabled = canGoBack;
			forwardButton.IsEnabled = canGoForward;

			var nodes = new List<TreeNode>();
			for (var n = node; n is not null; n = n.Parent) {
				// The assembly has the same name as its module
				if (n is AssemblyDocumentNode && nodes.Count != 0)
					break;
				nodes.Insert(0, n);
			}
			PathNodes = nodes;

			path.Children.Clear();
			for (int i = 0; i < nodes.Count; i++) {
				var part = nodes[i];
				bool isLast = i == nodes.Count - 1;
				var text = new ColoredTextBlock { ColoredText = part.Text, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
				if (isLast) {
					// Fills the rest of the bar
					text.Margin = new Thickness(6, 0);
					text.FontWeight = FontWeight.SemiBold;
					path.Children.Add(text);
					break;
				}
				text.MaxWidth = 260;
				var button = new Button { Classes = { "flat" }, Content = text };
				button.Click += (s, e) => NodeClicked?.Invoke(this, part);
				DockPanel.SetDock(button, Dock.Left);
				path.Children.Add(button);
				var separator = CreateArrow("M0,0 L4,4 L0,8", "MutedBrush", 1.2);
				DockPanel.SetDock(separator, Dock.Left);
				path.Children.Add(separator);
			}
		}
	}
}

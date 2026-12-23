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
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using dnlib.DotNet;
using dnSpy.Avalonia.Controls;
using dnSpy.Avalonia.Hex;
using dnSpy.Avalonia.TreeNodes;

namespace dnSpy.Avalonia {
	// The status bar: the debugger's status, the map of the current module's file and the current member's position
	sealed partial class MainWindow {
		TreeNode? statusBarNode;
		FileLayout? fileLayout;

		internal FileMap FileMap => fileMap;

		void InitializeStatusBar() {
			fileMap.RangeClicked += (layout, offset, length) => {
				if (GetHexFilename(FindDocument(layout.Module)) is string filename)
					OpenHexEditor(filename)?.Editor.Select(offset, length);
			};
			foreach (var button in new[] { tokenButton, rvaButton, offsetButton })
				button.Click += CopyPosition_Click;
		}

		// Called when another node is shown
		async void UpdateStatusBar() {
			var node = CurrentNode;
			if (node == statusBarNode && node is not null)
				return;
			statusBarNode = node;

			var member = node?.Reference as IMemberDef;
			var data = FileLayout.GetData(member);
			SetPosition(tokenButton, "Token", (node?.Reference as IMDTokenProvider)?.MDToken.Raw);
			SetPosition(rvaButton, "RVA", data is null ? null : (uint?)((member as MethodDef)?.RVA ?? (member as FieldDef)?.RVA));
			SetPosition(offsetButton, "Offset", (uint?)data?.offset);

			var module = GetModule(node);
			if (module is null || fileLayout?.Module != module)
				fileLayout = FileLayout.TryCreate(module);
			var layout = fileLayout;
			fileMap.Update(layout, Array.Empty<(long offset, long length)>());
			if (layout is null)
				return;
			IReadOnlyList<IMemberDef> members = node is NamespaceNode ns ? ns.Types : member is not null ? new[] { member } : Array.Empty<IMemberDef>();
			if (members.Count == 0)
				return;
			// A namespace can have thousands of methods
			var marks = await Task.Run(() => layout.GetRanges(members));
			if (statusBarNode == node && fileLayout == layout)
				fileMap.Update(layout, marks);
		}

		static ModuleDef? GetModule(TreeNode? node) {
			for (; node is not null; node = node.Parent) {
				if (node is DocumentNode documentNode)
					return documentNode.Document.ModuleDef;
			}
			return null;
		}

		static void SetPosition(Button button, string name, uint? value) {
			button.IsVisible = value is not null;
			button.Tag = value is null ? null : $"0x{value:X8}";
			button.Content = $"{name} {button.Tag}";
			ToolTip.SetTip(button, $"Copy {button.Tag}");
		}

		async void CopyPosition_Click(object? sender, RoutedEventArgs e) {
			if (sender is not Button { Tag: string text } button || Clipboard is null)
				return;
			await Clipboard.SetTextAsync(text);
			var content = button.Content;
			if (content as string == "Copied")
				return;
			// The status bar's other parts don't move
			button.MinWidth = button.Bounds.Width;
			button.Content = "Copied";
			DispatcherTimer.RunOnce(() => {
				button.ClearValue(MinWidthProperty);
				// Another node could've been selected
				if (button.Content as string == "Copied")
					button.Content = content;
			}, TimeSpan.FromSeconds(1));
		}
	}
}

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
using System.Linq;
using dnlib.DotNet;
using dnlib.DotNet.MD;
using dnlib.IO;
using dnlib.PE;

namespace dnSpy.Avalonia.Hex {
	enum FileRegionKind {
		Code,
		Metadata,
		Resources,
		Other,
	}

	// A part of a PE file. End is exclusive.
	readonly struct FileRegion {
		public long Start { get; }
		public long End { get; }
		public string Name { get; }
		public FileRegionKind Kind { get; }

		public FileRegion(long start, long end, string name, FileRegionKind kind) {
			Start = start;
			End = end;
			Name = name;
			Kind = kind;
		}
	}

	// Where things are in a .NET module's file: the sections, the metadata, the resources and the members
	sealed class FileLayout {
		public ModuleDefMD Module { get; }
		public long Length { get; }
		// Sorted, they don't overlap
		public IReadOnlyList<FileRegion> Regions { get; }

		FileLayout(ModuleDefMD module, long length, IReadOnlyList<FileRegion> regions) {
			Module = module;
			Length = length;
			Regions = regions;
		}

		// Returns null if the module isn't a file, eg. it was created or read from a process' memory
		public static FileLayout? TryCreate(ModuleDef? module) {
			if (module is not ModuleDefMD md || !md.Metadata.PEImage.IsFileImageLayout)
				return null;
			var peImage = md.Metadata.PEImage;
			long length = peImage.CreateReader().Length;
			if (length == 0)
				return null;
			var regions = new List<FileRegion> { new FileRegion(0, length, "headers", FileRegionKind.Other) };
			var cor20 = md.Metadata.ImageCor20Header;
			var metadata = GetRange(peImage, cor20.Metadata, length);
			foreach (var section in peImage.ImageSectionHeaders) {
				long start = section.PointerToRawData;
				long end = Math.Min(length, start + section.SizeOfRawData);
				// The C# and VB compilers put the method bodies and the metadata in the same section
				bool hasCode = metadata is not null && start <= metadata.Value.start && metadata.Value.start < end;
				Add(regions, start, end, hasCode ? "code" : section.DisplayName, hasCode ? FileRegionKind.Code : FileRegionKind.Other);
			}
			if (GetRange(peImage, cor20.Resources, length) is { } resources)
				Add(regions, resources.start, resources.end, "resources", FileRegionKind.Resources);
			if (metadata is not null)
				Add(regions, metadata.Value.start, metadata.Value.end, "metadata", FileRegionKind.Metadata);
			return new FileLayout(md, length, regions.OrderBy(a => a.Start).ToArray());
		}

		static (long start, long end)? GetRange(IPEImage peImage, ImageDataDirectory directory, long length) {
			if (directory.VirtualAddress == 0 || directory.Size == 0)
				return null;
			long start = (long)peImage.ToFileOffset(directory.VirtualAddress);
			return start < length ? (start, Math.Min(length, start + directory.Size)) : null;
		}

		// Replaces the old regions in the range
		static void Add(List<FileRegion> regions, long start, long end, string name, FileRegionKind kind) {
			if (start >= end)
				return;
			foreach (var old in regions.ToArray()) {
				if (old.End <= start || end <= old.Start)
					continue;
				regions.Remove(old);
				if (old.Start < start)
					regions.Add(new FileRegion(old.Start, start, old.Name, old.Kind));
				if (end < old.End)
					regions.Add(new FileRegion(end, old.End, old.Name, old.Kind));
			}
			regions.Add(new FileRegion(start, end, name, kind));
		}

		public FileRegion? FindRegion(long offset) {
			foreach (var region in Regions) {
				if (region.Start <= offset && offset < region.End)
					return region;
			}
			return null;
		}

		// The file offset and length of a method body (with its header) or a field's initial value
		public static (long offset, long length)? GetData(IMemberDef? member) {
			if (member?.Module is not ModuleDefMD module || !module.Metadata.PEImage.IsFileImageLayout)
				return null;
			var peImage = module.Metadata.PEImage;
			switch (member) {
			case MethodDef method when method.RVA != 0:
				long offset = (long)peImage.ToFileOffset(method.RVA);
				var reader = peImage.CreateReader();
				if (offset >= reader.Length)
					return null;
				reader.Position = (uint)offset;
				byte b = reader.ReadByte();
				// Tiny header: 1 byte, else a fat header (code size is at offset 4)
				if ((b & 3) == 2)
					return (offset, 1 + (b >> 2));
				if (offset + 12 > reader.Length)
					return (offset, 1);
				reader.Position = (uint)offset + 4;
				return (offset, 12 + reader.ReadUInt32());
			case FieldDef field when field.RVA != 0:
				return ((long)peImage.ToFileOffset(field.RVA), Math.Max(1, field.InitialValue?.Length ?? 1));
			default:
				return null;
			}
		}

		// The member's row in the metadata tables
		static (long offset, long length)? GetMetadataRow(IMDTokenProvider member, ModuleDefMD module) {
			var table = module.TablesStream.Get(member.MDToken.Table);
			uint rid = member.MDToken.Rid;
			// New members have a rid that's not in the file
			if (table is null || rid == 0 || rid > table.Rows)
				return null;
			return ((long)table.StartOffset + (rid - 1) * (long)table.RowSize, table.RowSize);
		}

		// All parts of the file that belong to a member: the method bodies, or its metadata row if it has no code
		public IReadOnlyList<(long offset, long length)> GetRanges(IEnumerable<IMemberDef> members) {
			var ranges = new List<(long offset, long length)>();
			foreach (var member in members) {
				int count = ranges.Count;
				foreach (var m in GetMembersWithData(member)) {
					if (m.Module == Module && GetData(m) is { } data && data.offset < Length)
						ranges.Add(data);
				}
				if (ranges.Count == count && member.Module == Module && GetMetadataRow(member, Module) is { } row)
					ranges.Add(row);
			}
			ranges.Sort();
			return ranges;
		}

		static IEnumerable<IMemberDef> GetMembersWithData(IMemberDef member) {
			switch (member) {
			case TypeDef type:
				return type.Methods.Concat<IMemberDef>(type.Fields).Concat(type.NestedTypes.SelectMany(GetMembersWithData));
			case PropertyDef property:
				return property.GetMethods.Concat(property.SetMethods).Concat(property.OtherMethods);
			case EventDef @event:
				return new[] { @event.AddMethod, @event.RemoveMethod, @event.InvokeMethod }.Concat(@event.OtherMethods).OfType<MethodDef>();
			default:
				return new[] { member };
			}
		}
	}
}

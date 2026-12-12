// See http://www.openkore.com/wiki/index.php/Field2_file_format
// for information about the file formats.
// gat_to_fld2

using System;
using System.Collections.Generic;
using System.IO;

internal static class GatToFld2
{
	private const byte TILE_NOWALK = 0;
	private const byte TILE_WALK = 1;
	private const byte TILE_SNIPE = 2;
	private const byte TILE_WATER = 4;
	private const byte TILE_CLIFF = 8;

	// conversion (ex. TILE_TYPE[0] = TILE_WALK = 1), (ex. TILE_TYPE[1] = TILE_NOWALK = 0)
	private static readonly byte[] TILE_TYPE = {
		TILE_WALK,                 // 0) Walkable
		TILE_NOWALK,               // 1) Non-walkable
		TILE_WATER,                // 2) Non-walkable water (not snipable)
		TILE_WALK | TILE_WATER,    // 3) Walkable water
		TILE_WATER | TILE_SNIPE,   // 4) Non-walkable water (snipable)
		TILE_CLIFF | TILE_SNIPE,   // 5) Cliff (snipable)
		TILE_CLIFF                 // 6) Cliff (not snipable)
	};

	private static int Main(string[] args)
	{
		string directory = args.Length > 0 ? args[0] : ".";

		foreach (string name in ListMaps(directory))
		{
			Console.WriteLine("[gat_to_fld2] Converting map '" + name + "'");

			try
			{
				string gat = Path.Combine(directory, name + ".gat");
				string rsw = Path.Combine(directory, name + ".rsw");
				string fld2 = Path.Combine(directory, name + ".fld2");

				GatToFld2File(gat, fld2, ReadWaterLevel(rsw));
			}
			catch (Exception ex)
			{
				Console.WriteLine("[gat_to_fld2] Error converting map '" + name + "': " + ex.Message);
			}
		}

		return 0;
	}

	private static IEnumerable<string> ListMaps(string directory)
	{
		List<string> maps = new List<string>();

		foreach (string file in Directory.EnumerateFiles(directory))
		{
			if (Path.GetExtension(file).Equals(".gat", StringComparison.OrdinalIgnoreCase))
			{
				maps.Add(Path.GetFileNameWithoutExtension(file));
			}
		}

		maps.Sort(StringComparer.Ordinal);
		return maps;
	}

	///
	/// float ReadWaterLevel(String rswFile)
	///
	/// Read the map's water level from the corresponding RSW file.
	private static float ReadWaterLevel(string rswFile)
	{
		using (FileStream file = File.Open(rswFile, FileMode.Open, FileAccess.Read))
		using (BinaryReader reader = new BinaryReader(file))
		{
			file.Seek(166, SeekOrigin.Begin);
			return reader.ReadSingle();
		}
	}

	///
	/// void GatToFld2File(String gat, String fld2, float waterLevel)
	///
	/// Convert a GAT file to the specified FLD2 file.
	private static void GatToFld2File(string gat, string fld2, float waterLevel)
	{
		using (FileStream input = File.Open(gat, FileMode.Open, FileAccess.Read))
		using (BinaryReader reader = new BinaryReader(input))
		using (FileStream output = File.Open(fld2, FileMode.Create, FileAccess.Write))
		using (BinaryWriter writer = new BinaryWriter(output))
		{
			// Read gat header. Yes we're assuming that maps are never larger than 2^16-1 blocks.
			byte[] header = reader.ReadBytes(14);
			if (header.Length < 14)
			{
				throw new InvalidDataException("GAT header is incomplete.");
			}

			uint width = ReadUInt32LittleEndian(header, 6);
			uint height = ReadUInt32LittleEndian(header, 10);

			writer.Write((ushort)width);
			writer.Write((ushort)height);

			while (true)
			{
				byte[] data = reader.ReadBytes(20);
				if (data.Length == 0)
				{
					break;
				}
				if (data.Length < 20)
				{
					throw new InvalidDataException("GAT block is incomplete.");
				}

				float a = BitConverter.ToSingle(data, 0);
				float b = BitConverter.ToSingle(data, 4);
				float c = BitConverter.ToSingle(data, 8);
				float d = BitConverter.ToSingle(data, 12);
				byte type = data[16];
				float averageDepth = (a + b + c + d) / 4;

				// Warn us for unknown/new block types.
				if (type >= TILE_TYPE.Length)
				{
					Console.WriteLine("[gat_to_fld2] An unknown blocktype (" + type + ") was found, please report this to the OpenKore devs.");
					// Treat as unwalkable.
					writer.Write(TILE_TYPE[1]);
				}
				// In contrast to what the else-if condition tells you,
				// we're actually checking whether this block is below the map's water level.
				else if (averageDepth > waterLevel)
				{
					byte tile = TILE_TYPE[type];
					writer.Write((byte)(((tile & TILE_WATER) == TILE_WATER) ? tile : tile | TILE_WATER));
				}
				else
				{
					writer.Write(TILE_TYPE[type]);
				}
			}
		}
	}

	private static uint ReadUInt32LittleEndian(byte[] data, int offset)
	{
		return (uint)(data[offset]
			| (data[offset + 1] << 8)
			| (data[offset + 2] << 16)
			| (data[offset + 3] << 24));
	}
}

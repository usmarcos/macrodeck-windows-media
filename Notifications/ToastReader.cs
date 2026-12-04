using System.Xml.Linq;
using Microsoft.Data.Sqlite;

namespace WindowsMedia.Notifications;

/// <summary>One Windows toast as stored by the notification platform.</summary>
public sealed record ToastRecord(string Key, DateTimeOffset Arrival, string App, string Title, string Body, string? ImageSource);

/// <summary>
/// Reads the toasts the Action Center currently holds from %LOCALAPPDATA%\Microsoft\Windows\Notifications.
/// The database is in WAL mode and locked by the platform, so it is read from a temporary copy.
/// </summary>
public static class ToastReader
{
	private static readonly string SourceDirectory = Path.Combine(
		Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Notifications");

	private static readonly string[] Files = ["wpndatabase.db", "wpndatabase.db-wal", "wpndatabase.db-shm"];

	private static readonly Dictionary<string, string> FriendlyNames = new(StringComparer.OrdinalIgnoreCase)
	{
		["macrodeck"] = "Macro Deck",
		["msedge"] = "Edge",
		["whatsappdesktop"] = "WhatsApp",
		["chrome"] = "Chrome",
		["screensketch"] = "Ferramenta de Captura",
		["powershell"] = "PowerShell",
	};

	public static IReadOnlyList<ToastRecord> Read()
	{
		var temp = Directory.CreateTempSubdirectory("md-wpn-");
		try
		{
			foreach (var file in Files)
			{
				var source = Path.Combine(SourceDirectory, file);
				if (File.Exists(source))
				{
					File.Copy(source, Path.Combine(temp.FullName, file), overwrite: true);
				}
			}

			var database = Path.Combine(temp.FullName, Files[0]);
			if (!File.Exists(database))
			{
				return [];
			}

			using var connection = new SqliteConnection($"Data Source={database};Mode=ReadOnly;Pooling=False");
			connection.Open();
			using var command = connection.CreateCommand();
			command.CommandText =
				"""
				SELECT n.Id, h.PrimaryId, n.ArrivalTime, n.Payload,
				       (SELECT AssetValue FROM HandlerAssets a WHERE a.HandlerId = h.RecordId AND a.AssetKey = 'DisplayName')
				FROM Notification n JOIN NotificationHandler h ON h.RecordId = n.HandlerId
				WHERE n.Type = 'toast'
				""";

			var result = new List<ToastRecord>();
			using var reader = command.ExecuteReader();
			while (reader.Read())
			{
				var payload = reader.IsDBNull(3) ? null : reader.GetFieldValue<byte[]>(3);
				if (payload is null || Parse(payload) is not { } toast)
				{
					continue;
				}

				var arrival = DateTimeOffset.FromFileTime(reader.GetInt64(2));
				var app = reader.IsDBNull(4) ? AppName(reader.GetString(1)) : reader.GetString(4);
				result.Add(new ToastRecord($"{reader.GetInt64(0)}:{reader.GetInt64(2)}", arrival, app, toast.Title, toast.Body, toast.Image));
			}

			return result;
		}
		finally
		{
			try { temp.Delete(recursive: true); } catch (IOException) { /* temp cleanup is best effort */ }
		}
	}

	private static (string Title, string Body, string? Image)? Parse(byte[] payload)
	{
		try
		{
			var xml = XDocument.Parse(System.Text.Encoding.UTF8.GetString(payload).TrimStart('﻿'));
			var texts = xml.Descendants("text").Select(t => t.Value.Trim()).Where(t => t.Length > 0).ToList();
			if (texts.Count == 0)
			{
				return null;
			}

			// Hero first, then an inline picture, then the small app logo.
			var images = xml.Descendants("image").ToList();
			var image = (images.FirstOrDefault(i => (string?)i.Attribute("placement") == "hero")
				?? images.FirstOrDefault(i => (string?)i.Attribute("placement") is null)
				?? images.FirstOrDefault())?.Attribute("src")?.Value;
			return (texts[0], string.Join(" ", texts.Skip(1)), image);
		}
		catch (System.Xml.XmlException)
		{
			return null;
		}
	}

	private static string AppName(string primaryId)
	{
		// Desktop apps register a path ("{GUID}\...\powershell.exe"); packaged apps register "Publisher.App_hash!App".
		var id = primaryId.Split('!')[0];
		var name = id.Contains(Path.DirectorySeparatorChar) || id.Contains(Path.AltDirectorySeparatorChar)
			? Path.GetFileNameWithoutExtension(id)
			: System.Text.RegularExpressions.Regex.Replace(id, "_[a-z0-9]{13}$", "").Split('.')[^1];
		if (FriendlyNames.TryGetValue(name, out var friendly))
		{
			return friendly;
		}

		return name.Length > 0 ? char.ToUpperInvariant(name[0]) + name[1..] : name;
	}
}

using Common.Observe;
using Serilog;
using System.Text.Json;
using System.Xml.Serialization;

namespace Common;

public interface IIoWrapper
{
	void MkDirIfNotExists(string path);
	bool DirExists(string path);
	string[] GetFiles(string path);

	T? DeserializeJson<T>(string file);
	bool TryDeserializeXml<T>(string file, out T? result) where T : new();
	void MoveFailedFile(string fromPath, string toPath);
	void Copy(string from, string to, bool overwrite);
	bool WriteToFile(string path, string content);
	void Cleanup(string dir);
}

public class IoWrapper : IIoWrapper
{
	private static readonly ILogger _logger = LogContext.ForClass<IoWrapper>();

	public void MkDirIfNotExists(string path)
	{
		using var trace1 = Tracing.Trace(nameof(MkDirIfNotExists));
		if (!DirExists(path))
		{
			using var trace2 = Tracing.Trace("CreateDirectory");
			Directory.CreateDirectory(path);
		}
	}

	public bool DirExists(string path)
	{
		using var trace1 = Tracing.Trace(nameof(DirExists));
		return Directory.Exists(path);
	}

	public string[] GetFiles(string path)
	{
		using var trace1 = Tracing.Trace(nameof(GetFiles));
		var files = Directory.GetFiles(path);

		trace1?.AddTag("numFiles", files.Length);

		return files;
	}

	public T? DeserializeJson<T>(string file)
	{
		using var trace1 = Tracing.Trace(nameof(DeserializeJson));

		using (var reader = new StreamReader(file))
		{
			return JsonSerializer.Deserialize<T>(reader.ReadToEnd(), new JsonSerializerOptions() { PropertyNameCaseInsensitive = true });
		}
	}

	public bool TryDeserializeXml<T>(string file, out T? result) 
		where T : new()
	{
		result = new T();

		using var trace = Tracing.Trace(nameof(TryDeserializeXml));
		if (!File.Exists(file)) return false;

		XmlSerializer serializer = new XmlSerializer(typeof(T), new XmlRootAttribute("Creator"));
		using (Stream stream = new FileStream(file, FileMode.Open))
		{
			try
			{
				result = (T?)serializer.Deserialize(stream);
				return true;
			}
			catch (Exception)
			{
				_logger.Error("Failed to deserialize XML.");
				return false;
			}
		}
	}

	public void MoveFailedFile(string fromPath, string toPath)
	{
		using var trace = Tracing.Trace(nameof(MoveFailedFile));
		try
		{
			MkDirIfNotExists(toPath);
			toPath = Path.Join(toPath, Path.GetFileName(fromPath));
			File.Copy(fromPath, toPath, overwrite: true);

		}
		catch (Exception)
		{
			_logger.Error("Failed to move file.");
		}
	}

	public void Copy(string from, string to, bool overwrite)
	{
		using var trace1 = Tracing.Trace(nameof(Copy))
									.WithTag("overwrite", overwrite.ToString());
		File.Copy(from, to, overwrite);
	}

	public bool WriteToFile(string path, string content)
	{
		using var trace = Tracing.Trace(nameof(WriteToFile));
		try
		{
			File.WriteAllText(path, content);
			return true;
		}
		catch (Exception)
		{
			_logger.Error("Failed to write file.");
			return false;
		}
	}

	public void Cleanup(string dir)
	{
		using var trace = Tracing.Trace(nameof(Cleanup));
		if (!DirExists(dir))
			return;

		using var trace2 = Tracing.Trace("DeleteDir");

		try
		{
			Directory.Delete(dir, recursive: true);
		}
		catch (Exception)
		{
			_logger.Error("Failed to clean up working directory.");
		}
	}
}

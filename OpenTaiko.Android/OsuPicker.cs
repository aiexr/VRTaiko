#if QUEST
using Android.App;
using Android.Content;
using Android.Provider;
using Uri = Android.Net.Uri;

namespace OpenTaiko.Android;

public partial class MainActivity {
	private const int ArchiveRequest = 710, FolderRequest = 711;
	private readonly CancellationTokenSource _importStop = new();

	private void PickOsu(bool folder) => RunOnUiThread(() => {
		using var intent = new Intent(folder ? Intent.ActionOpenDocumentTree : Intent.ActionOpenDocument);
		intent.AddFlags(ActivityFlags.GrantReadUriPermission);
		if (!folder) {
			intent.AddCategory(Intent.CategoryOpenable!);
			intent.SetType("*/*"); // .osz has no consistent Android MIME type
			intent.PutExtra(Intent.ExtraAllowMultiple, true);
		}
		try {
			StartActivityForResult(intent, folder ? FolderRequest : ArchiveRequest);
		} catch (Exception ex) when (ex is ActivityNotFoundException or Java.Lang.SecurityException) {
			_renderActions.Enqueue(() => LogNotification.PopWarning("Picker unavailable. Copy .osz files to Songs over USB."));
		}
	});

	protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data) {
		base.OnActivityResult(requestCode, resultCode, data);
		if (requestCode is not (ArchiveRequest or FolderRequest) || resultCode != Result.Ok || data == null) return;
		var inputs = new List<Uri>();
		if (data.ClipData is { } clip) {
			for (int i = 0; i < clip.ItemCount; i++)
				if (clip.GetItemAt(i)?.Uri is { } item) inputs.Add(item);
		} else if (data.Data != null) inputs.Add(data.Data);
		if (inputs.Count == 0) return;
		var resolver = ContentResolver!;
		var stop = _importStop.Token;
		_renderActions.Enqueue(() => _game?.ImportOsu(songs => {
			if (requestCode == FolderRequest) return ImportTree(resolver, inputs[0], songs, stop);
			return inputs.Sum(uri => OsuImport.ImportFile(songs, Source(resolver, uri, "map.osz"), stop));
		}));
	}

	private static OsuImport.Source Source(ContentResolver resolver, Uri uri, string name) =>
		new(name, () => resolver.OpenInputStream(uri) ?? throw new IOException("Unable to read the selected file."));

	// Android grants a content URI rather than a filesystem path. Copy just the
	// maps and the tracks they use, without requesting write or all-files access.
	private static int ImportTree(ContentResolver resolver, Uri tree, string songs, CancellationToken stop) {
		var pending = new Stack<string>();
		var visited = new HashSet<string>();
		pending.Push(DocumentsContract.GetTreeDocumentId(tree)!);
		string[] fields = { "document_id", "_display_name", "mime_type" };
		int added = 0;
		while (pending.TryPop(out string? parent)) {
			stop.ThrowIfCancellationRequested();
			if (!visited.Add(parent)) continue;
			var children = DocumentsContract.BuildChildDocumentsUriUsingTree(tree, parent)!;
			var files = new List<OsuImport.Source>();
			using (var rows = resolver.Query(children, fields, null, null, null)) {
				if (rows == null) continue;
				while (rows.MoveToNext()) {
					stop.ThrowIfCancellationRequested();
					string id = rows.GetString(0)!;
					if (rows.GetString(2) == DocumentsContract.Document.MimeTypeDir) {
						pending.Push(id);
						continue;
					}
					string name = rows.GetString(1) ?? "";
					if (Path.GetExtension(name).ToLowerInvariant() is not (".osu" or ".osz") && !OsuImport.IsAudio(name)) continue;
					var uri = DocumentsContract.BuildDocumentUriUsingTree(tree, id)!;
					files.Add(Source(resolver, uri, name));
				}
			}
			foreach (var archive in files.Where(f => f.Name.EndsWith(".osz", StringComparison.OrdinalIgnoreCase)))
				added += OsuImport.ImportFile(songs, archive, stop);
			added += OsuImport.ImportSet(songs, files, stop);
		}
		return added;
	}
}
#endif

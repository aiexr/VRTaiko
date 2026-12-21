using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace OpenTaiko.Android;

// These values cross the native boundary in quest_install_frame (Drum.hpp).
internal enum InstallPhase { Off, Checking, Copying, StorageError, DataError, Starting }
internal enum InstallCommand { Exit = -1, Wait, Retry }

internal static class QuestInstallation {
	// Keep presenting OpenXR frames on the GL thread. Only one worker can write
	// game data; it must finish before a retry, game construction or teardown.
	public static bool Run(Func<string?> resolveRoot, Action<string, Action<int, int>, CancellationToken> install,
		Func<InstallPhase, int, InstallCommand> present, Action<Exception> report) {
		using var stop = new CancellationTokenSource();
		while (true) {
			int percent = -1;
			var job = Task.Run(() => {
				try {
					string? root = resolveRoot();
					if (string.IsNullOrWhiteSpace(root)) throw new IOException("Quest game storage is unavailable.");
					Directory.CreateDirectory(root);
					// Even an already-installed game needs writable storage for saves.
					using (var probe = new FileStream(Path.Combine(root, Path.GetRandomFileName()), FileMode.CreateNew,
						FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) probe.WriteByte(1);
					install(root, (done, total) => {
						if (total > 0) Volatile.Write(ref percent, (int)Math.Min(99, 100L * done / total));
					}, stop.Token);
					return null;
				} catch (OperationCanceledException) when (stop.IsCancellationRequested) {
					return null;
				} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) {
					return ex;
				}
			});
			Exception? failure;
			try {
				do {
					int current = Volatile.Read(ref percent);
					if (present(current < 0 ? InstallPhase.Checking : InstallPhase.Copying, Math.Max(0, current)) == InstallCommand.Exit)
						return false;
				} while (!job.IsCompleted);
			} finally {
				if (!job.IsCompleted) stop.Cancel();
				failure = job.GetAwaiter().GetResult();
			}
			if (failure == null) return present(InstallPhase.Starting, 100) != InstallCommand.Exit;
			report(failure);
			var phase = failure is InvalidDataException ? InstallPhase.DataError : InstallPhase.StorageError;
			InstallCommand command;
			do { command = present(phase, 0); } while (command == InstallCommand.Wait);
			if (command == InstallCommand.Exit) return false;
		}
	}
}

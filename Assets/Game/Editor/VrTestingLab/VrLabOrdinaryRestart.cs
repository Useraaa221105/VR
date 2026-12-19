#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

namespace Podz.EditorLab
{
    public static partial class VrLabSession
    {
        const string RestartScenario = "Verify Ordinary Save Restart";
        const string RestartGuidKey = "Podz.VrLab.CompletedOrdinaryGuid";
        const string RestartHashKey = "Podz.VrLab.CompletedOrdinarySha256";
        const string RestartSeedKey = "Podz.VrLab.CompletedOrdinarySeed";
        const string RestartReadyKey = "Podz.VrLab.CompletedOrdinaryReady";
        const string RestartPreActiveKey = "Podz.VrLab.CompletedOrdinaryPreActive";
        const string RestartInputBytesKey = "Podz.VrLab.RestartInputBytes";
        const int RestartSnapshotMaxBytes = 64 * 1024;
        const string FullOrdinaryScenario = "Test Ordinary Full";
        const string FullOrdinarySixScenario = "Test Ordinary Six Hunts";

        // Public Automation/Pipeline entry intentionally accepts no path or external save.
        public static void RestartOrdinaryLastCompleted()
        {
            string id = SessionState.GetString(RestartGuidKey, "");
            string hash = SessionState.GetString(RestartHashKey, "");
            if (!SessionState.GetBool(RestartReadyKey, false) || string.IsNullOrEmpty(id) || string.IsNullOrEmpty(hash))
                throw new InvalidOperationException("No completed ordinary VR lab run was recorded in this Editor session.");
            ReadValidatedCheckpoint(id, hash);
            Prepare(RestartScenario, false, SessionState.GetInt(RestartSeedKey, 20261218), null, false, id);
        }

        static string CheckedOrdinaryPath(string id)
        {
            if (!Guid.TryParseExact(id, "N", out var guid) || guid == Guid.Empty || guid.ToString("N") != id)
                throw new InvalidOperationException("Invalid ordinary lab run ID.");
            var root = Path.GetFullPath(Path.Combine(Application.temporaryCachePath, "podz-vr-lab"));
            var directory = Path.Combine(root, id);
            var path = Path.Combine(directory, "ordinary.json");
            foreach (var member in new[] { root, directory, path })
                if ((File.GetAttributes(member) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidOperationException("Ordinary lab checkpoint may not use a redirect, link or junction.");
            if (!File.Exists(path) || new FileInfo(path).Length > 4 * 1024 * 1024)
                throw new InvalidOperationException("Missing or oversized ordinary lab save.");
            return path;
        }

        static string Fingerprint(byte[] bytes)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
        }

        static SaveData ReadValidatedCheckpoint(string id, string hash = null)
        {
            var bytes = File.ReadAllBytes(CheckedOrdinaryPath(id));
            return ValidateCheckpointBytes(bytes, hash);
        }

        static SaveData ValidateCheckpointBytes(byte[] bytes, string hash)
        {
            if (hash != null && !string.Equals(Fingerprint(bytes), hash, StringComparison.Ordinal))
                throw new InvalidOperationException("Ordinary lab checkpoint no longer matches the original SHA-256.");
            var save = JsonUtility.FromJson<SaveData>(System.Text.Encoding.UTF8.GetString(bytes));
            if (save == null || !save.dragonDefeated || !save.dragonScaleCollected || !save.hasCleaver
                || !save.hasHammer || !save.hasShield || save.adventure == null || save.adventure.victories < 1
                || (save.adventure.floors & 15) != 15 || !save.finiteVegetables)
                throw new InvalidOperationException("Expected a normally saved four-floor adventure, three tools and a claimed trophy.");
            return save;
        }

        static void RememberExactRestartInput(string id, string hash)
        {
            var bytes = File.ReadAllBytes(CheckedOrdinaryPath(id));
            if (bytes.Length == 0 || bytes.Length > RestartSnapshotMaxBytes)
                throw new InvalidOperationException("The isolated save is outside the restart snapshot limits.");
            ValidateCheckpointBytes(bytes, hash);
            SessionState.SetString(RestartInputBytesKey, Convert.ToBase64String(bytes));
        }

        // Narrow adoption for a completed run from the immediately preceding instrumentation revision.
        // Accept an existing lab output ID only, and use the persisted digest from its actual return event.
        public static void AdoptCompletedOrdinaryRun(string outputId)
            => AdoptCompletedOrdinaryRunImpl(outputId, null);

        // Accept an earlier timestamp token only when it cryptographically reconstructs every pre-exit byte.
        public static void AdoptCompletedOrdinaryRunAfterShutdown(string outputId, string preExitActiveToken)
            => AdoptCompletedOrdinaryRunImpl(outputId, preExitActiveToken);

        static void AdoptCompletedOrdinaryRunImpl(string outputId, string preExitActiveToken)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Exit Play Mode and wait for compilation first.");
            if (!System.Text.RegularExpressions.Regex.IsMatch(outputId ?? "", @"\A[0-9]{8}-[0-9]{6}-[0-9a-f]{8}\z"))
                throw new ArgumentException("Expected a local lab output ID, not a path.", nameof(outputId));
            var run = Path.Combine(LabRoot, outputId);
            var reportPath = Path.Combine(run, "report.json");
            foreach (var member in new[] { LabRoot, run, reportPath })
                if ((File.GetAttributes(member) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidOperationException("Evidence must be a regular local lab run, with no redirects.");
            if (new FileInfo(reportPath).Length > 4 * 1024 * 1024)
                throw new InvalidOperationException("Lab report exceeds expected bounds.");
            var report = JsonUtility.FromJson<LabReport>(File.ReadAllText(reportPath));
            if (report == null || report.title != FullOrdinaryScenario || report.isCheatProfile || report.samples < 1
                || report.state != "play mode exited" || report.observations == null)
                throw new InvalidOperationException("Expected a finalized ordinary full-run report.");
            var returned = report.observations.LastOrDefault(o => o.name == "dragon-real-return-with-trophy"
                && o.status == "PASS");
            var matched = System.Text.RegularExpressions.Regex.Match(returned?.detail ?? "", @"SHA256=([0-9a-fA-F]{64})\b");
            if (!matched.Success) throw new InvalidOperationException("Report has no trusted post-return save hash.");
            var hash = matched.Groups[1].Value.ToUpperInvariant();
            var prefix = outputId.Substring(outputId.Length - 8);
            var temp = Path.Combine(Application.temporaryCachePath, "podz-vr-lab");
            if ((File.GetAttributes(temp) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("Expected a local temporary lab directory.");
            var ids = Directory.EnumerateDirectories(temp, prefix + "*", SearchOption.TopDirectoryOnly)
                .Select(p => Path.GetFileName(p))
                .Where(id => id.StartsWith(prefix, StringComparison.Ordinal) && Guid.TryParseExact(id, "N", out _))
                .Take(2).ToArray();
            if (ids.Length != 1) throw new InvalidOperationException("The prior ordinary run save ID is absent or ambiguous.");
            var finalHash = FinalizeCheckpointHash(ids[0], hash, preExitActiveToken);
            CommitRestartTicket(ids[0], finalHash, report.seed);
            Debug.Log($"[VR lab] Adopted ordinary restart SHA: pre={hash}; post={finalHash}; no profile writes.");
        }

        static readonly System.Text.RegularExpressions.Regex ActiveClockToken = new System.Text.RegularExpressions.Regex(
            @"(?m)^\s*""active""\s*:\s*(-?[0-9]+(?:\.[0-9]+)?(?:[eE][+-]?[0-9]+)?)\s*,");

        static System.Text.RegularExpressions.Match ReadActiveToken(byte[] bytes)
        {
            var matches = ActiveClockToken.Matches(System.Text.Encoding.UTF8.GetString(bytes));
            if (matches.Count != 1) throw new InvalidOperationException("Expected exactly one serialized active adventure clock.");
            return matches[0];
        }

        static string FinalizeCheckpointHash(string id, string preHash, string preToken)
        {
            var finalBytes = File.ReadAllBytes(CheckedOrdinaryPath(id));
            var finalHash = Fingerprint(finalBytes);
            if (!string.Equals(finalHash, preHash, StringComparison.Ordinal))
            {
                var current = ReadActiveToken(finalBytes).Groups[1];
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                var ns = System.Globalization.NumberStyles.Float;
                if (string.IsNullOrEmpty(preToken) || preToken.Length > 40
                    || !double.TryParse(preToken, ns, ci, out var before)
                    || !double.TryParse(current.Value, ns, ci, out var after)
                    || double.IsNaN(before) || double.IsInfinity(before) || double.IsNaN(after) || double.IsInfinity(after)
                    || before < 0d || after < before || after - before > 2d)
                    throw new InvalidOperationException("Exit save changed more than an expected active-clock increment.");
                var serialized = System.Text.Encoding.UTF8.GetString(finalBytes);
                var reverted = serialized.Substring(0, current.Index) + preToken
                    + serialized.Substring(current.Index + current.Length);
                if (!string.Equals(Fingerprint(System.Text.Encoding.UTF8.GetBytes(reverted)), preHash, StringComparison.Ordinal))
                    throw new InvalidOperationException("Non-clock bytes changed after the verified adventure checkpoint.");
            }
            ReadValidatedCheckpoint(id, finalHash);
            return finalHash;
        }

        static void CommitRestartTicket(string id, string finalHash, int savedSeed)
        {
            SessionState.SetString(RestartGuidKey, id);
            SessionState.SetString(RestartHashKey, finalHash);
            SessionState.SetInt(RestartSeedKey, savedSeed);
            SessionState.SetBool(RestartReadyKey, true);
            SessionState.EraseString(RestartPreActiveKey);
        }

        static void FinalizeOrdinaryRestartAfterExit()
        {
            if (SessionState.GetString(PendingKey, "") != FullOrdinaryScenario && SessionState.GetString(PendingKey, "") != FullOrdinarySixScenario) return;
            var id = SessionState.GetString(SaveSystem.VrLabSessionKey, "");
            var checkpointId = SessionState.GetString(RestartGuidKey, "");
            var preHash = SessionState.GetString(RestartHashKey, "");
            var preActive = SessionState.GetString(RestartPreActiveKey, "");
            if (string.IsNullOrEmpty(checkpointId) || id != checkpointId || string.IsNullOrEmpty(preHash)) return;
            try
            {
                var finalHash = FinalizeCheckpointHash(id, preHash, preActive);
                CommitRestartTicket(id, finalHash, SessionState.GetInt(RestartSeedKey, 20261218));
                Debug.Log($"[VR lab] Finalized ordinary restart SHA: pre={preHash}; post={finalHash}; only an allowed active clock tick can differ.");
            }
            catch (Exception ex)
            {
                SessionState.SetBool(RestartReadyKey, false);
                Debug.LogError("[VR lab] Refusing to finalize ordinary restart checkpoint: " + ex.Message);
            }
        }

        static void RememberCompletedOrdinaryRun()
        {
            if ((title != FullOrdinaryScenario && title != FullOrdinarySixScenario) || !SaveSystem.VrLabProfileActive || SaveSystem.VrLabProfileCheats
                || DebugOverlay.TestMode || Guide.God || DungeonManager.I == null || DungeonManager.I.InDungeon
                || !observations.Exists(o => o.name == "dragon-real-return-with-trophy" && o.status == "PASS")) return;
            try
            {
                var id = SessionState.GetString(SaveSystem.VrLabSessionKey, "");
                var bytes = File.ReadAllBytes(CheckedOrdinaryPath(id));
                string hash = Fingerprint(bytes);
                ReadValidatedCheckpoint(id, hash);
                SessionState.SetString(RestartGuidKey, id);
                SessionState.SetString(RestartHashKey, hash);
                SessionState.SetInt(RestartSeedKey, seed);
                SessionState.SetString(RestartPreActiveKey, ReadActiveToken(bytes).Groups[1].Value);
                SessionState.SetBool(RestartReadyKey, false);
                Check("ordinary-restart-checkpoint", true, $"Trusted isolated save for this Editor session. SHA256={hash}");
            }
            catch (Exception ex) { Check("ordinary-restart-checkpoint", false, ex.Message); }
        }

        static IEnumerator RunOrdinaryRestart()
        {
            for (int i = 0; i < 180 && (GameFlow.I?.Save == null || PlayerRig.I == null || !PlayerRig.I.IsXR); i++)
                yield return null;
            var id = SessionState.GetString(SaveSystem.VrLabSessionKey, "");
            var hash = SessionState.GetString(RestartHashKey, "");
            if (id != SessionState.GetString(RestartGuidKey, "") || string.IsNullOrEmpty(hash)
                || !SessionState.GetBool(RestartReadyKey, false))
                throw new InvalidOperationException("Restart cannot prove ownership of its ordinary save.");
            var savedInput = SessionState.GetString(RestartInputBytesKey, "");
            if (string.IsNullOrEmpty(savedInput) || savedInput.Length > ((RestartSnapshotMaxBytes + 2) / 3) * 4)
                throw new InvalidOperationException("Missing or oversized pre-Play save snapshot.");
            var inputBytes = Convert.FromBase64String(savedInput);
            if (inputBytes.Length == 0 || inputBytes.Length > RestartSnapshotMaxBytes)
                throw new InvalidOperationException("Invalid pre-Play save snapshot size.");
            var expected = ValidateCheckpointBytes(inputBytes, hash);
            // Gameplay's initial adventure update can autosave. Reprove exact input by allowing
            // only a bounded active-clock advance; all other current bytes still have to match.
            var bootHash = FinalizeCheckpointHash(id, hash, ReadActiveToken(inputBytes).Groups[1].Value);
            var live = GameFlow.I?.Save;
            var rig = PlayerRig.I;
            Check("ordinary-restart-file", live != null && rig != null && rig.IsXR && SaveSystem.VrLabProfileActive
                && !SaveSystem.VrLabProfileCheats && !DebugOverlay.TestMode && !Guide.God,
                $"GameFlow boot from verified isolated bytes. pre-Play SHA256={hash}; post-boot SHA256={bootHash}; only an active-clock tick may differ. No fixture writes.");
            if (live == null || rig == null) yield break;
            bool scene = DungeonManager.I != null && !DungeonManager.I.InDungeon
                && GameFlow.I.State == (expected.finished ? DayState.Night : DayState.Prep);
            Check("ordinary-restart-town", scene, $"Started in tavern. saved finished={expected.finished}, actual day state={GameFlow.I.State}");
            bool persisted = live.dragonDefeated == expected.dragonDefeated
                && live.dragonScaleCollected == expected.dragonScaleCollected && live.finished == expected.finished;
            Check("ordinary-restart-finish-and-trophy", persisted,
                $"dragonDefeated={live.dragonDefeated}; trophy={live.dragonScaleCollected}; finished={live.finished}");
            bool tools = live.hasCleaver == expected.hasCleaver && live.hasHammer == expected.hasHammer
                && live.hasShield == expected.hasShield && rig.Has(ToolType.Cleaver)
                && rig.Has(ToolType.Hammer) && rig.Has(ToolType.Shield);
            Check("ordinary-restart-tools", tools, "Saved flags and all three unlocked tools restored on real player rig.");
            var a = live.adventure;
            var b = expected.adventure;
            bool adventure = a != null && a.floors == b.floors && a.attempts == b.attempts && a.victories == b.victories
                && a.deaths == b.deaths && a.collected == b.collected && a.spoiled == b.spoiled
                && a.income == b.income && a.expenses == b.expenses && a.dishes == b.dishes && a.orders == b.orders
                && Mathf.Approximately(a.best, b.best) && Mathf.Approximately(a.winningTime, b.winningTime)
                && Mathf.Approximately(a.dragonTotal, b.dragonTotal)
                && a.active >= b.active && a.active - b.active <= 2f
                && (a.hunts ?? Array.Empty<int>()).SequenceEqual(b.hunts ?? Array.Empty<int>());
            Check("ordinary-restart-adventure", adventure,
                $"floors={a?.floors}; attempts={a?.attempts}; victories={a?.victories}; loot collected={a?.collected}");
            var cold = expected.fridge ?? new System.Collections.Generic.List<ItemCount>();
            var pack = expected.backpack ?? new System.Collections.Generic.List<ItemCount>();
            bool stock = live.coins == expected.coins && Wallet.Coins == expected.coins && live.day == expected.day
                && live.elixirs == expected.elixirs && Elixirs.Count == expected.elixirs
                && cold.All(e => Inventory.Fridge.Count(e.id) == e.n) && Inventory.Fridge.Total == cold.Sum(e => e.n)
                && pack.All(e => Inventory.Backpack.Count(e.id) == e.n) && Inventory.Backpack.Total == pack.Sum(e => e.n);
            Check("ordinary-restart-stock", stock, $"wallet={Wallet.Coins}; day={live.day}; persisted inventory rehydrated.");
            RequestCapture("ordinary-restart-restored-tavern");
            yield return null;
        }
    }
}
#endif

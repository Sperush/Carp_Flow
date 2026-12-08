import * as admin from "firebase-admin";
import {
  SettleMode,
  getMonthlyGlobalGemReward,
  getWeeklyLeagueGemReward,
  resolveSettleTargets,
} from "./seasonMath";
import { settleLeaderboardSeason } from "./settlement";

interface CliArgs {
  mode: SettleMode;
  seasonOverride?: number;
  dryRun: boolean;
}

function parseCliArgs(argv: string[]): CliArgs {
  let mode: SettleMode = "auto";
  let seasonOverride: number | undefined;
  let dryRun = false;

  for (let i = 0; i < argv.length; i++) {
    const arg = argv[i];
    if (arg === "--dry-run") {
      dryRun = true;
    } else if (arg.startsWith("--mode=")) {
      const val = arg.slice("--mode=".length).trim().toLowerCase();
      if (val === "weekly" || val === "monthly" || val === "auto") {
        mode = val;
      } else {
        throw new Error(`Invalid --mode value: ${val}`);
      }
    } else if (arg === "--mode" && i + 1 < argv.length) {
      const val = argv[++i].trim().toLowerCase();
      if (val === "weekly" || val === "monthly" || val === "auto") {
        mode = val;
      } else {
        throw new Error(`Invalid --mode value: ${val}`);
      }
    } else if (arg.startsWith("--season=")) {
      const parsed = Number.parseInt(arg.slice("--season=".length).trim(), 10);
      if (!Number.isFinite(parsed) || parsed <= 0) {
        throw new Error(`Invalid --season value: ${arg}`);
      }
      seasonOverride = parsed;
    } else if (arg === "--season" && i + 1 < argv.length) {
      const parsed = Number.parseInt(argv[++i].trim(), 10);
      if (!Number.isFinite(parsed) || parsed <= 0) {
        throw new Error(`Invalid --season value: ${parsed}`);
      }
      seasonOverride = parsed;
    }
  }

  return { mode, seasonOverride, dryRun };
}

function initFirebaseAdmin(): admin.app.App {
  if (admin.apps.length > 0 && admin.apps[0]) {
    return admin.apps[0];
  }

  const projectId = process.env.FIREBASE_PROJECT_ID || "carp-flow";
  const rawSecret = process.env.FIREBASE_SERVICE_ACCOUNT_JSON?.trim();

  if (rawSecret) {
    const jsonText = rawSecret.startsWith("{")
      ? rawSecret
      : Buffer.from(rawSecret, "base64").toString("utf8");
    const serviceAccount = JSON.parse(jsonText) as admin.ServiceAccount;
    return admin.initializeApp({
      credential: admin.credential.cert(serviceAccount),
      projectId,
    });
  }

  return admin.initializeApp({
    credential: admin.credential.applicationDefault(),
    projectId,
  });
}

async function main(): Promise<void> {
  const { mode, seasonOverride, dryRun } = parseCliArgs(process.argv.slice(2));
  const now = new Date();
  const targets = resolveSettleTargets(mode, now, seasonOverride);

  if (dryRun) {
    console.log(
      JSON.stringify(
        {
          dryRun: true,
          utcNow: now.toISOString(),
          mode,
          targets,
        },
        null,
        2
      )
    );
    return;
  }

  if (targets.length === 0) {
    console.log(
      JSON.stringify(
        {
          utcNow: now.toISOString(),
          mode,
          message: "No settlement due at this UTC date/day.",
          results: [],
        },
        null,
        2
      )
    );
    return;
  }

  initFirebaseAdmin();
  const db = admin.firestore();
  const results = [];

  for (const target of targets) {
    const res = await settleLeaderboardSeason(db, {
      kind: target.kind,
      seasonId: target.seasonId,
      seasonNumber: target.seasonNumber,
      maxScore: target.maxScore,
      getReward:
        target.kind === "league_weekly"
          ? getWeeklyLeagueGemReward
          : getMonthlyGlobalGemReward,
    });
    results.push(res);
  }

  console.log(
    JSON.stringify(
      {
        utcNow: now.toISOString(),
        mode,
        results,
      },
      null,
      2
    )
  );
}

main().catch((err) => {
  console.error("[runSettle] Failed:", err);
  process.exit(1);
});

import * as admin from "firebase-admin";
import { logger } from "firebase-functions";
import { onRequest } from "firebase-functions/v2/https";
import { onSchedule } from "firebase-functions/v2/scheduler";
import {
  MAX_MONTHLY_STARS,
  MAX_WEEKLY_STARS,
  formatMonthlySeasonId,
  formatWeeklySeasonId,
  getMonthlyGlobalGemReward,
  getMonthlySeasonId,
  getPreviousMonthlySeasonId,
  getPreviousWeeklySeasonNumber,
  getWeeklyLeagueGemReward,
  getWeeklySeasonNumber,
} from "./seasonMath";
import { settleLeaderboardSeason } from "./settlement";

admin.initializeApp();
const db = admin.firestore();

export const settleWeeklyLeague = onSchedule(
  {
    schedule: "0 0 * * 1",
    timeZone: "UTC",
    region: "asia-southeast1",
    memory: "512MiB",
    timeoutSeconds: 540,
  },
  async () => {
    const now = new Date();
    const curWeek = getWeeklySeasonNumber(now);
    const prevWeek = getPreviousWeeklySeasonNumber(now);
    if (prevWeek >= curWeek) {
      logger.info("[settleWeeklyLeague] Initial season active; nothing to settle.", {
        curWeek,
      });
      return;
    }

    const seasonId = formatWeeklySeasonId(prevWeek);
    const res = await settleLeaderboardSeason(db, {
      kind: "league_weekly",
      seasonId,
      seasonNumber: prevWeek,
      maxScore: MAX_WEEKLY_STARS,
      getReward: getWeeklyLeagueGemReward,
    });
    logger.info("[settleWeeklyLeague] Settled weekly season", res);
  }
);

export const settleMonthlyGlobal = onSchedule(
  {
    schedule: "0 0 1 * *",
    timeZone: "UTC",
    region: "asia-southeast1",
    memory: "512MiB",
    timeoutSeconds: 540,
  },
  async () => {
    const now = new Date();
    const prevMonth = getPreviousMonthlySeasonId(now);
    const seasonId = formatMonthlySeasonId(prevMonth);

    const res = await settleLeaderboardSeason(db, {
      kind: "global_monthly",
      seasonId,
      seasonNumber: prevMonth,
      maxScore: MAX_MONTHLY_STARS,
      getReward: getMonthlyGlobalGemReward,
    });
    logger.info("[settleMonthlyGlobal] Settled monthly global season", res);
  }
);

export const getServerSeasonClock = onRequest(
  {
    region: "asia-southeast1",
    cors: true,
  },
  (_req, res) => {
    const now = new Date();
    const weeklySeason = getWeeklySeasonNumber(now);
    const monthlySeason = getMonthlySeasonId(now);

    res.status(200).json({
      serverUtcMs: now.getTime(),
      weeklySeason,
      monthlySeason,
      weeklySeasonId: formatWeeklySeasonId(weeklySeason),
      monthlySeasonId: formatMonthlySeasonId(monthlySeason),
    });
  }
);

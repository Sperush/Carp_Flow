export const SEASON_EPOCH_UTC_MS = Date.UTC(2026, 0, 5, 0, 0, 0); // Monday 2026-01-05 00:00:00 UTC
export const MS_PER_DAY = 86_400_000;
export const MAX_WEEKLY_STARS = 15;
export const MAX_MONTHLY_STARS = 75;

export function getWeeklySeasonNumber(now: Date = new Date()): number {
  const daysSinceEpoch = (now.getTime() - SEASON_EPOCH_UTC_MS) / MS_PER_DAY;
  const weeks = Math.floor(daysSinceEpoch / 7);
  return Math.max(1, weeks + 1);
}

export function getPreviousWeeklySeasonNumber(now: Date = new Date()): number {
  return Math.max(1, getWeeklySeasonNumber(now) - 1);
}

export function getMonthlySeasonId(now: Date = new Date()): number {
  return now.getUTCFullYear() * 100 + (now.getUTCMonth() + 1);
}

export function getPreviousMonthlySeasonId(now: Date = new Date()): number {
  let year = now.getUTCFullYear();
  let month = now.getUTCMonth(); // 0-11; equals previous 1-based month for Feb..Dec
  if (month === 0) {
    year -= 1;
    month = 12;
  }
  return year * 100 + month;
}

export function formatWeeklySeasonId(seasonNum: number): string {
  return `league_w${seasonNum}`;
}

export function formatMonthlySeasonId(seasonId: number): string {
  return `global_m${seasonId}`;
}

export function getWeeklyLeagueGemReward(rank: number): number {
  if (rank === 1) return 600;
  if (rank === 2) return 350;
  if (rank === 3) return 200;
  if (rank <= 5) return 150;
  if (rank <= 10) return 100;
  if (rank <= 25) return 50;
  if (rank <= 50) return 25;
  return 15;
}

export function getMonthlyGlobalGemReward(rank: number): number {
  if (rank === 1) return 1500;
  if (rank === 2) return 900;
  if (rank === 3) return 550;
  if (rank <= 5) return 350;
  if (rank <= 10) return 200;
  if (rank <= 25) return 100;
  if (rank <= 50) return 50;
  return 25;
}

export type SettleMode = "weekly" | "monthly" | "auto";

export interface SettleTarget {
  kind: "league_weekly" | "global_monthly";
  seasonId: string;
  seasonNumber: number;
  maxScore: number;
}

export function resolveSettleTargets(
  mode: SettleMode,
  now: Date = new Date(),
  seasonOverride?: number
): SettleTarget[] {
  const targets: SettleTarget[] = [];

  if (mode === "weekly") {
    const curWeek = getWeeklySeasonNumber(now);
    const weekNum =
      seasonOverride !== undefined
        ? seasonOverride
        : getPreviousWeeklySeasonNumber(now);
    if (seasonOverride !== undefined || (curWeek > 1 && weekNum < curWeek)) {
      targets.push({
        kind: "league_weekly",
        seasonId: formatWeeklySeasonId(weekNum),
        seasonNumber: weekNum,
        maxScore: MAX_WEEKLY_STARS,
      });
    }
    return targets;
  }

  if (mode === "monthly") {
    const monthId =
      seasonOverride !== undefined
        ? seasonOverride
        : getPreviousMonthlySeasonId(now);
    targets.push({
      kind: "global_monthly",
      seasonId: formatMonthlySeasonId(monthId),
      seasonNumber: monthId,
      maxScore: MAX_MONTHLY_STARS,
    });
    return targets;
  }

  // auto mode: settle weekly on Monday UTC and/or monthly on the 1st of month UTC
  if (now.getUTCDay() === 1) {
    const curWeek = getWeeklySeasonNumber(now);
    const prevWeek = getPreviousWeeklySeasonNumber(now);
    if (curWeek > 1 && prevWeek < curWeek) {
      targets.push({
        kind: "league_weekly",
        seasonId: formatWeeklySeasonId(prevWeek),
        seasonNumber: prevWeek,
        maxScore: MAX_WEEKLY_STARS,
      });
    }
  }

  if (now.getUTCDate() === 1) {
    const prevMonth = getPreviousMonthlySeasonId(now);
    targets.push({
      kind: "global_monthly",
      seasonId: formatMonthlySeasonId(prevMonth),
      seasonNumber: prevMonth,
      maxScore: MAX_MONTHLY_STARS,
    });
  }

  return targets;
}

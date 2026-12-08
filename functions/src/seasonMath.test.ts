import assert from "node:assert/strict";
import test from "node:test";
import {
  formatMonthlySeasonId,
  formatWeeklySeasonId,
  getMonthlyGlobalGemReward,
  getMonthlySeasonId,
  getPreviousMonthlySeasonId,
  getPreviousWeeklySeasonNumber,
  getWeeklyLeagueGemReward,
  getWeeklySeasonNumber,
  resolveSettleTargets,
} from "./seasonMath";

test("weekly season clock follows Monday 00:00 UTC epoch", () => {
  const epoch = new Date("2026-01-05T00:00:00.000Z");
  assert.equal(getWeeklySeasonNumber(epoch), 1);
  assert.equal(formatWeeklySeasonId(1), "league_w1");

  const endOfWeek1 = new Date("2026-01-11T23:59:59.000Z");
  assert.equal(getWeeklySeasonNumber(endOfWeek1), 1);

  const startOfWeek2 = new Date("2026-01-12T00:00:00.000Z");
  assert.equal(getWeeklySeasonNumber(startOfWeek2), 2);
  assert.equal(getPreviousWeeklySeasonNumber(startOfWeek2), 1);
});

test("monthly season clock and January rollover handle year boundary", () => {
  const dec = new Date("2026-12-03T12:00:00.000Z");
  assert.equal(getMonthlySeasonId(dec), 202612);
  assert.equal(getPreviousMonthlySeasonId(dec), 202611);
  assert.equal(formatMonthlySeasonId(202612), "global_m202612");

  const jan = new Date("2027-01-01T00:00:00.000Z");
  assert.equal(getMonthlySeasonId(jan), 202701);
  assert.equal(getPreviousMonthlySeasonId(jan), 202612);
});

test("weekly and monthly reward brackets match ProgressService", () => {
  assert.equal(getWeeklyLeagueGemReward(1), 600);
  assert.equal(getWeeklyLeagueGemReward(2), 350);
  assert.equal(getWeeklyLeagueGemReward(3), 200);
  assert.equal(getWeeklyLeagueGemReward(5), 150);
  assert.equal(getWeeklyLeagueGemReward(10), 100);
  assert.equal(getWeeklyLeagueGemReward(25), 50);
  assert.equal(getWeeklyLeagueGemReward(50), 25);
  assert.equal(getWeeklyLeagueGemReward(51), 15);

  assert.equal(getMonthlyGlobalGemReward(1), 1500);
  assert.equal(getMonthlyGlobalGemReward(2), 900);
  assert.equal(getMonthlyGlobalGemReward(3), 550);
  assert.equal(getMonthlyGlobalGemReward(5), 350);
  assert.equal(getMonthlyGlobalGemReward(10), 200);
  assert.equal(getMonthlyGlobalGemReward(25), 100);
  assert.equal(getMonthlyGlobalGemReward(50), 50);
  assert.equal(getMonthlyGlobalGemReward(100), 25);
});

test("resolveSettleTargets handles weekly, monthly, combined, non-boundary, and override", () => {
  // Non-boundary Wednesday -> auto yields empty
  const wednesday = new Date("2026-12-03T12:00:00.000Z");
  assert.deepEqual(resolveSettleTargets("auto", wednesday), []);

  // Monday non-1st (2026-12-07) -> auto settles weekly only
  const monday = new Date("2026-12-07T00:05:00.000Z");
  const expectedWeek = getPreviousWeeklySeasonNumber(monday);
  assert.deepEqual(resolveSettleTargets("auto", monday), [
    {
      kind: "league_weekly",
      seasonId: formatWeeklySeasonId(expectedWeek),
      seasonNumber: expectedWeek,
      maxScore: 15,
    },
  ]);

  // 1st of month non-Monday (2026-12-01 is Tuesday) -> auto settles monthly only
  const decFirst = new Date("2026-12-01T00:05:00.000Z");
  assert.deepEqual(resolveSettleTargets("auto", decFirst), [
    {
      kind: "global_monthly",
      seasonId: "global_m202611",
      seasonNumber: 202611,
      maxScore: 75,
    },
  ]);

  // Monday AND 1st of month (2026-06-01 is Monday) -> auto settles BOTH
  const juneFirstMonday = new Date("2026-06-01T00:05:00.000Z");
  const junePrevWeek = getPreviousWeeklySeasonNumber(juneFirstMonday);
  assert.deepEqual(resolveSettleTargets("auto", juneFirstMonday), [
    {
      kind: "league_weekly",
      seasonId: formatWeeklySeasonId(junePrevWeek),
      seasonNumber: junePrevWeek,
      maxScore: 15,
    },
    {
      kind: "global_monthly",
      seasonId: "global_m202605",
      seasonNumber: 202605,
      maxScore: 75,
    },
  ]);

  // Explicit override
  assert.deepEqual(resolveSettleTargets("weekly", wednesday, 48), [
    {
      kind: "league_weekly",
      seasonId: "league_w48",
      seasonNumber: 48,
      maxScore: 15,
    },
  ]);
});

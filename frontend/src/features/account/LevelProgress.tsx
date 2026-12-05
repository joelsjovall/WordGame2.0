import type { components } from '../../services/api/generated.ts'

type Progression = components['schemas']['PlayerProgressionResponse']

const segments = 10

// F065: level and XP come from the server; the client only draws them.
export function LevelProgress({ progression }: { progression: Progression }) {
  const { level, xp, levelXp, nextLevelXp } = progression
  const span = nextLevelXp === null ? 0 : nextLevelXp - levelXp
  const earned = nextLevelXp === null ? span : xp - levelXp
  const filled =
    nextLevelXp === null
      ? segments
      : Math.floor((segments * earned) / Math.max(span, 1))
  return (
    <div className="level-progress">
      <span className="wg-badge level-badge">Level {level}</span>
      <div
        className="xp-bar"
        role="progressbar"
        aria-label={`Progress to level ${level + 1}`}
        aria-valuemin={0}
        aria-valuemax={nextLevelXp === null ? 1 : span}
        aria-valuenow={nextLevelXp === null ? 1 : earned}
        aria-valuetext={
          nextLevelXp === null
            ? 'Maximum level reached'
            : `${earned} of ${span} XP`
        }
      >
        {Array.from({ length: segments }, (_, index) => (
          <span key={index} data-filled={index < filled} />
        ))}
      </div>
      <p className="xp-label">
        {nextLevelXp === null
          ? `${xp} XP · Maximum level`
          : `${xp} XP · ${nextLevelXp - xp} XP to level ${level + 1}`}
      </p>
    </div>
  )
}

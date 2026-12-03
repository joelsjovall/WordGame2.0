## Implementation roadmap (13 phases)

The architecture specification is in `docs/accounts/` (start with `docs/accounts/README.md`). It is the single source of truth. Each phase below is a separate sub-issue with its own security requirements and tests. Implement them one at a time, in order.

- [ ] 1. Architecture audit – F067
- [ ] 2. Identity and database foundation – F068
- [ ] 3. Guest identity security – F069
- [ ] 4. Authentication and session foundation – F070
- [ ] 5. Registration, login, logout and auth state – F071
- [ ] 6. Guest account linking – F072
- [ ] 7. Email verification and transactional email – F073
- [ ] 8. Password recovery – F074
- [ ] 9. Player profile (statistics, history, Unranked) – F075
- [ ] 10. Party history decision and persistence – F076
- [ ] 11. Account settings, privacy, export and deletion – F077
- [ ] 12. Security review and production readiness – F078
- [ ] 13. Leaderboard on the ranking system – F079 (rating and rank stay in F040, #42)

Security is built and tested in every phase. Phase 12 is a final review, not the first time security is added.

Related, outside F058: pixel redesign F059–F061, avatars F062, match details F063, gameplay settings F064, XP and levels F065, friends F066.

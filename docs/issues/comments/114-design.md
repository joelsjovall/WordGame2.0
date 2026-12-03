## Design reference for this Issue

Visual design for the account screens is in `design/wordgame-pixel-design/`:

| Screen | Reference | Ticket |
|---|---|---|
| Sign up (mobile, 2 steps: account → avatar) | `reference/SignUp.dc.html` | F071 |
| Sign up (desktop web) | `reference/SignUpDesktop.dc.html` | F071 |
| Log in (email + password) | `reference/LogIn.dc.html` | F071 |
| Profile (statistics, history, Unranked) | `reference/MyProfile.dc.html` | F075 |
| Settings | `reference/Settings.dc.html` | F064 (gameplay), F077 (account) |

Scope notes:
- The profile shows only F038 statistics and history, and **Unranked** until F040 exists. XP and levels are F065; the Friends tab is F066 and stays hidden.
- Screens still to design with the F059 components: verify email, forgot and reset password, the guest-progress confirmation (F072 Case C), the sessions list, data export and delete confirmation.

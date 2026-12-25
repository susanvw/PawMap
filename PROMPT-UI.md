Act as a senior UI/UX designer and usability reviewer. Review the user experience of every app in this repository. Treat this as a product usability review, separate from any technical debt, architecture, or code quality audit.

First, inspect the apps and their documentation so you understand what each app is for and who uses it. Then explore the available screens and user flows. Review the experience from a user’s perspective, including:

- Whether it is clear what each app is for and what users can do
- Navigation, information layout, labels, and page hierarchy
- How easy it is to complete common tasks
- Confusing, repetitive, or unnecessary steps
- Forms, validation, feedback, errors, empty states, and loading states
- Visual consistency, readability, responsive layouts, and accessibility
- Whether important actions and status information are easy to find
- Places where users may hesitate, make mistakes, or lose their work

Base findings on screens, flows, and files you can actually inspect. For each finding, include the app and screen or flow, what the user may experience, why it is a problem, and a concrete improvement. Separate verified observations from anything you could not confirm.

Do not change application code during the review. If the repository has UX specs or issue files, update them with the findings while preserving their existing format. Add new issues only when there is clear evidence. Avoid duplicating existing items; update or link them where appropriate.

Prioritize the recommendations by user impact and effort. Present them as a numbered list with:

- A concise title
- App and screen or flow
- The usability problem
- A specific proposed improvement
- Priority and a brief reason
- Dependencies, if any

When the review and any documentation updates are complete, summarize what you reviewed and show the prioritized recommendations. Recommend one first improvement, then stop and wait for my explicit approval. After I approve, work on only that item, report what changed, and ask before starting the next one.

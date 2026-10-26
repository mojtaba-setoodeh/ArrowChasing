# AI Engineering Note

## How I Used AI

I used ChatGPT as a development assistant during the ArrowChasing implementation, primarily for:

- Discussing implementation approaches and design alternatives.
- Generating and refining code snippets and test scenarios.
- Reviewing C#, ASP.NET Core, React, and TypeScript implementations.
- Investigating errors and suggesting possible fixes.
- Improving documentation and project configuration.

AI was used as a supporting tool rather than as an authority for technical decisions.

I reviewed the suggested implementations, tested the application, and validated the behavior against the assignment requirements.

## AI Engineering Standards for a Team

As a Senior Software Engineer, I would establish the following guidelines.

### Allowed Uses

- Generating boilerplate code and initial implementations.
- Suggesting refactoring opportunities and design alternatives.
- Assisting with unit and integration test creation.
- Explaining unfamiliar frameworks and investigating errors.
- Drafting technical documentation.

### Mandatory Human Review

- All AI-generated code must undergo the same code review process as manually written code.
- Developers must understand and be able to explain the code they submit.
- Business rules, concurrency, error handling, and security-sensitive implementations require particular attention.
- AI-generated tests must be reviewed to ensure they verify actual requirements rather than simply confirm the implementation.
- Code must pass automated tests and relevant quality checks before merging.
- Confidential source code, customer data, and credentials must not be submitted to unapproved AI services.

### What I Would Not Trust AI to Do Independently

- Make architectural decisions without considering business requirements and operational constraints.
- Define or change financial calculations and settlement rules without independent verification.
- Approve security-sensitive code or handle production credentials.
- Guarantee thread safety, scalability, or correctness based only on generated code.
- Replace engineering judgment, peer review, or production monitoring.

## My Approach

AI can improve development speed, but it does not transfer accountability away from engineers.

**Use AI to accelerate implementation and learning, while keeping design decisions, verification, and ownership with the engineering team.**

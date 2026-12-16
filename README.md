# SchoolPro ERP Showcase

SchoolPro is a multi-school ERP for administrators, teachers and parents. This public portfolio edition uses generated school records and local demo accounts. It demonstrates school-specific branding and role-based access through a React web app and an ASP.NET Core API.

## Workflows to try

- **School administration** — manage student records, link parents, assign teachers and maintain academic settings.
- **Attendance and timetable** — mark a class roster for a full day or lesson period and view weekly schedules.
- **Assessments and report cards** — enter marks, publish completed results and view the published report card from a parent account.
- **Fee records** — track amounts, due dates and payment status. The office records payment manually.
- **Parent portal** — view records for linked children, including attendance, grades and fees.

## AI-assisted development

This project was developed with AI assistance. The showcase gives interviewers the source and a runnable demo to discuss implementation decisions, including school scoping in the API, publishing controls for assessments, and the trade-offs of using generated fixtures for local testing.

## Run locally

Install the .NET 10 SDK and a Node.js version supported by Vite 8. From the repository root, start the API in one terminal. The signing key is generated for that session.

```bash
export Jwt__Key="$(openssl rand -hex 32)"
dotnet run --project backend/SchoolPro.Api.csproj --launch-profile http
```

Start the web app in a second terminal.

```bash
npm --prefix frontend ci
npm --prefix frontend run dev
```

Open [Demo School](http://localhost:5173/?school=demo-school), choose **Admin**, and sign in with the generated local fixture account.

- Email: `admin@schoolpro.local`
- Password: `Showcase-Local-Admin-2026!`

The API uses a local SQLite database in Development and generates demo records on startup. Demo seeding in this edition is restricted to Development.

## Project structure

- [frontend](frontend/) — React, TypeScript and Vite
- [backend](backend/) — ASP.NET Core, EF Core, JWT and database migrations
- [automation](automation/) — Java and Selenium test sources for authentication and role access

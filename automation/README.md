# SchoolPro browser automation

This standalone Maven project runs end-to-end browser checks with Java, Selenium WebDriver, and JUnit 5. Its dependencies and test sources are isolated from the frontend and backend.

## Requirements

- Java 17 or newer
- Maven 3.9 or newer
- Google Chrome installed
- SchoolPro frontend and API running (normally localhost ports 5173 and 5125)

Selenium Manager resolves a compatible ChromeDriver when needed.

## Run locally

From this directory:

```sh
mvn test
```

Chrome runs headless by default. Set `SCHOOLPRO_HEADLESS=false` to watch the browser:

```sh
SCHOOLPRO_HEADLESS=false mvn test
```

## Configure the base URL and accounts

Defaults match the local demo seed data. Set environment variables to use another test database or deployment. Keep real account credentials out of source control.

```sh
export SCHOOLPRO_BASE_URL="http://localhost:5173"
export SCHOOLPRO_SCHOOL_NAME="CS DAV PUBLIC SCHOOL" # optional if only one school exists
export SCHOOLPRO_ADMIN_EMAIL="admin@schoolpro.local"
export SCHOOLPRO_ADMIN_PASSWORD="Showcase-Local-Admin-2026!"
export SCHOOLPRO_TEACHER_EMAIL="teacher@schoolpro.local"
export SCHOOLPRO_TEACHER_PASSWORD="Showcase-Local-Teacher-2026!"
export SCHOOLPRO_PARENT_EMAIL="parent.aj10a002@ajuniversity.local"
export SCHOOLPRO_PARENT_PASSWORD="Showcase-Local-Parent-2026!"
mvn test
```

The parent defaults to the seeded AJ10A002 test account. Override it if that account is not present in your local database. The tests do not create, edit, or delete application records.

You can also use Maven properties, for example:

```sh
mvn test -Dschoolpro.baseUrl=http://localhost:5173 -Dschoolpro.headless=false
```

## Coverage

- Admin, teacher, and parent sign-in
- Inline error on invalid credentials
- Sign-out returns to login
- Unauthenticated redirect from protected routes
- Role-specific navigation visibility
- Admin page smoke checks for Students, Attendance, Academics, Assessments, Fees & grades, and School identity

Test code is under `src/test/java/local/schoolpro`.

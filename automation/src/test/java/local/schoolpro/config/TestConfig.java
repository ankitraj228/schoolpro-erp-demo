package local.schoolpro.config;

public final class TestConfig {
    private TestConfig() {}

    public static String baseUrl() {
        return value("schoolpro.baseUrl", "SCHOOLPRO_BASE_URL", "http://localhost:5173");
    }
    public static String schoolName() {
        return value("schoolpro.schoolName", "SCHOOLPRO_SCHOOL_NAME", "");
    }
    public static String adminEmail() {
        return value("schoolpro.admin.email", "SCHOOLPRO_ADMIN_EMAIL", "admin@schoolpro.local");
    }
    public static String adminPassword() {
        return value("schoolpro.admin.password", "SCHOOLPRO_ADMIN_PASSWORD", "Showcase-Local-Admin-2026!");
    }
    public static String teacherEmail() {
        return value("schoolpro.teacher.email", "SCHOOLPRO_TEACHER_EMAIL", "teacher@schoolpro.local");
    }
    public static String teacherPassword() {
        return value("schoolpro.teacher.password", "SCHOOLPRO_TEACHER_PASSWORD", "Showcase-Local-Teacher-2026!");
    }
    public static String parentEmail() {
        return value("schoolpro.parent.email", "SCHOOLPRO_PARENT_EMAIL", "parent.aj10a002@ajuniversity.local");
    }
    public static String parentPassword() {
        return value("schoolpro.parent.password", "SCHOOLPRO_PARENT_PASSWORD", "Showcase-Local-Parent-2026!");
    }
    public static boolean headless() {
        return Boolean.parseBoolean(value("schoolpro.headless", "SCHOOLPRO_HEADLESS", "true"));
    }

    private static String value(String property, String environmentVariable, String fallback) {
        String configured = System.getProperty(property);
        if (configured == null || configured.isBlank()) configured = System.getenv(environmentVariable);
        return configured == null || configured.isBlank() ? fallback : configured.trim();
    }
}

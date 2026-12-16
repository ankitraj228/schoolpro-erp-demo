package local.schoolpro.tests;

import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertTrue;

import java.time.Duration;
import local.schoolpro.config.TestConfig;
import local.schoolpro.pages.LoginPage;
import local.schoolpro.pages.WorkspacePage;
import org.junit.jupiter.api.Test;
import org.openqa.selenium.support.ui.ExpectedConditions;
import org.openqa.selenium.support.ui.WebDriverWait;

class RoleAccessTest extends UiTestBase {
    @Test
    void adminCanOpenPhaseOneWorkspacePages() {
        new LoginPage(driver).open().signIn(TestConfig.adminEmail(), TestConfig.adminPassword());
        WorkspacePage workspace = new WorkspacePage(driver);
        workspace.waitUntilLoaded();

        assertPage(workspace, "Students", "Students");
        assertPage(workspace, "Attendance", "Attendance");
        assertPage(workspace, "Academics", "Academics");
        assertPage(workspace, "Assessments", "Assessments");
        assertPage(workspace, "Fees & grades", "Fees and grades");
        assertPage(workspace, "School identity", "Personalise your workspace");
    }

    @Test
    void teacherDoesNotSeeAdminOnlyNavigation() {
        new LoginPage(driver).open().signIn(TestConfig.teacherEmail(), TestConfig.teacherPassword());
        WorkspacePage workspace = new WorkspacePage(driver);
        workspace.waitUntilLoaded();
        assertTrue(workspace.hasNavigationLink("Assessments"));
        assertFalse(workspace.hasNavigationLink("School identity"));
        assertFalse(workspace.hasNavigationLink("Schools"));
    }

    @Test
    void parentDoesNotSeeStaffWorkflows() {
        new LoginPage(driver).open().signIn(TestConfig.parentEmail(), TestConfig.parentPassword());
        WorkspacePage workspace = new WorkspacePage(driver);
        workspace.waitUntilLoaded();
        assertFalse(workspace.hasNavigationLink("Attendance"));
        assertFalse(workspace.hasNavigationLink("Academics"));
        assertFalse(workspace.hasNavigationLink("Assessments"));
        assertTrue(workspace.hasNavigationLink("Fees & grades"));
    }

    @Test
    void unauthenticatedVisitorIsRedirectedFromProtectedPage() {
        driver.get(TestConfig.baseUrl() + "/academics");
        new WebDriverWait(driver, Duration.ofSeconds(10)).until(ExpectedConditions.urlContains("/login"));
        assertTrue(new LoginPage(driver).isOpen());
    }

    private void assertPage(WorkspacePage workspace, String link, String expectedHeading) {
        workspace.navigateTo(link);
        new WebDriverWait(driver, Duration.ofSeconds(10)).until(ignored -> workspace.heading().contains(expectedHeading));
        assertTrue(workspace.heading().contains(expectedHeading),
                () -> "Expected heading containing '" + expectedHeading + "' after opening " + link);
    }
}

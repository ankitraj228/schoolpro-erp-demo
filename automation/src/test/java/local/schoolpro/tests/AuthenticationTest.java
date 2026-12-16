package local.schoolpro.tests;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;

import java.time.Duration;
import local.schoolpro.config.TestConfig;
import local.schoolpro.pages.LoginPage;
import local.schoolpro.pages.WorkspacePage;
import org.junit.jupiter.api.Test;
import org.openqa.selenium.By;
import org.openqa.selenium.support.ui.ExpectedConditions;
import org.openqa.selenium.support.ui.WebDriverWait;

class AuthenticationTest extends UiTestBase {
    @Test
    void adminCanSignInAndSignOut() {
        new LoginPage(driver).open().signIn(TestConfig.adminEmail(), TestConfig.adminPassword());
        WorkspacePage workspace = new WorkspacePage(driver);
        workspace.waitUntilLoaded();
        assertEquals("Admin", workspace.role());
        assertTrue(workspace.heading().startsWith("Hello,"));

        workspace.signOut();
        new WebDriverWait(driver, Duration.ofSeconds(10)).until(ExpectedConditions.urlContains("/login"));
        assertTrue(new LoginPage(driver).isOpen());
    }

    @Test
    void teacherCanSignIn() {
        new LoginPage(driver).open().signIn(TestConfig.teacherEmail(), TestConfig.teacherPassword());
        WorkspacePage workspace = new WorkspacePage(driver);
        workspace.waitUntilLoaded();
        assertEquals("Teacher", workspace.role());
        assertTrue(workspace.hasNavigationLink("Attendance"));
        assertTrue(workspace.hasNavigationLink("Academics"));
    }

    @Test
    void parentCanSignInAndSeeChildArea() {
        new LoginPage(driver).open().signIn(TestConfig.parentEmail(), TestConfig.parentPassword());
        WorkspacePage workspace = new WorkspacePage(driver);
        workspace.waitUntilLoaded();
        assertEquals("Parent", workspace.role());
        assertTrue(workspace.hasNavigationLink("Students"));
        assertTrue(new org.openqa.selenium.support.ui.WebDriverWait(driver, Duration.ofSeconds(10))
                .until(ExpectedConditions.visibilityOfElementLocated(By.xpath("//main//*[normalize-space()='Your children']")))
                .isDisplayed());
    }

    @Test
    void invalidPasswordShowsInlineError() {
        new LoginPage(driver).open().signIn(TestConfig.adminEmail(), "definitely-wrong-password");
        assertEquals("Invalid email or password.", new LoginPage(driver).errorText());
        assertTrue(driver.getCurrentUrl().contains("/login"));
    }
}

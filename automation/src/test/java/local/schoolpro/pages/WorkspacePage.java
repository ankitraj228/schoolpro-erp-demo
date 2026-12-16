package local.schoolpro.pages;

import java.util.List;
import org.openqa.selenium.By;
import org.openqa.selenium.WebDriver;
import org.openqa.selenium.support.ui.ExpectedConditions;

public class WorkspacePage extends BasePage {
    public WorkspacePage(WebDriver driver) {
        super(driver);
    }

    public void waitUntilLoaded() {
        wait.until(ExpectedConditions.visibilityOfElementLocated(By.cssSelector(".app-shell")));
    }

    public String heading() {
        return wait.until(ExpectedConditions.visibilityOfElementLocated(By.cssSelector("main h1"))).getText();
    }

    public String role() {
        return wait.until(ExpectedConditions.visibilityOfElementLocated(By.cssSelector(".topbar-user-copy small"))).getText();
    }

    public boolean hasNavigationLink(String label) {
        return driver.findElements(navLink(label)).stream().anyMatch(element -> element.isDisplayed());
    }

    public void navigateTo(String label) {
        wait.until(ExpectedConditions.elementToBeClickable(navLink(label))).click();
        wait.until(ExpectedConditions.visibilityOfElementLocated(By.cssSelector("main h1")));
    }

    public List<String> visibleNavigationLabels() {
        return driver.findElements(By.cssSelector("nav[aria-label='Main navigation'] a span:last-child"))
                .stream().map(element -> element.getText().trim()).filter(text -> !text.isBlank()).toList();
    }

    public void signOut() {
        wait.until(ExpectedConditions.elementToBeClickable(By.xpath(
                "//button[contains(@class,'app-signout') and contains(normalize-space(.),'Sign out')]"))).click();
    }

    private By navLink(String label) {
        return By.xpath("//nav[@aria-label='Main navigation']//a[span[last()][normalize-space()=\"" + label + "\"]]");
    }
}

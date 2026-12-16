package local.schoolpro.pages;

import local.schoolpro.config.TestConfig;
import org.openqa.selenium.By;
import org.openqa.selenium.WebDriver;
import org.openqa.selenium.support.ui.ExpectedConditions;
import org.openqa.selenium.support.ui.Select;

public class LoginPage extends BasePage {
    private final By emailInput = By.name("login-email");
    private final By passwordInput = By.name("login-password");
    private final By schoolSelect = By.cssSelector(".login-form select");
    private final By submitButton = By.cssSelector("button.login-submit");

    public LoginPage(WebDriver driver) {
        super(driver);
    }

    public LoginPage open() {
        driver.get(TestConfig.baseUrl() + "/login");
        wait.until(ExpectedConditions.visibilityOfElementLocated(emailInput));
        return this;
    }

    public void signIn(String email, String password) {
        wait.until(ExpectedConditions.visibilityOfElementLocated(emailInput)).clear();
        driver.findElement(emailInput).sendKeys(email);
        driver.findElement(passwordInput).clear();
        driver.findElement(passwordInput).sendKeys(password);
        if (!TestConfig.schoolName().isBlank() && !driver.findElements(schoolSelect).isEmpty()) {
            new Select(driver.findElement(schoolSelect)).selectByVisibleText(TestConfig.schoolName());
        }
        wait.until(ExpectedConditions.elementToBeClickable(submitButton)).click();
    }

    public String errorText() {
        return wait.until(ExpectedConditions.visibilityOfElementLocated(By.xpath(
                "//*[normalize-space()='Invalid email or password.' or normalize-space()='Invalid email, password, or school selection.']")))
                .getText();
    }

    public boolean isOpen() {
        return !driver.findElements(emailInput).isEmpty();
    }
}

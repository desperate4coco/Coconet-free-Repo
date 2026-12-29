// Addresses and the public half of the signing key. None of it is secret.
// Never put an API key in here: everyone who has the app could read it.
static class Shop
{
    public static string BuyPage = ""; // where people can get a code, https://...
    public static string Site = "https://coconet-app.netlify.app/"; // where the app looks for updates; keep this address working for older copies
    public static string UpdateKey = "<RSAKeyValue><Modulus>v/hBjLUsPw0/KYOCykXMycmS5CxAwNw3sZBIM1FI+kLhjf8iDgHpV/7C+buzV74PxUx9kkefyoDzP394SRfT0t3NhLUwTmvjXb2ogmtPzlvWbmMbTH0aqu8z9aMaN344moSVOl6xgL1xoIy13Ih11EbJ6RwG8bxTwE+GHMS4H80OlQ49C36P9KQsNhGMoNzLnyFEMyw1DCV44oMo3XyPZrhUeg1Moif8/YLG7MhtAzauKAvus9CyiEAmBdaKihtwfNu18fLucGD/GqZH8+3hAb5bHbWe+v+hCUBId4twBwzuRSZ4MhHrpo5bghnboCBLr7DsWD7ATzq3CE5ctBm3FqT0HxNmz346c428im8m1aiaxciiYA1UX5r3pS9080+7fF3W9oWQf3aCxdMyyh5xQHyXcU9cFISE5ZqiM6NwgUwN9ozA+Es7kVnEjxNuIaht7tyVFJp73JU4+bjxp0DQKQ2g5qa3S00pd+py+cIqt8b7M4SalxJdJxM4Vsnx4ZXh</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>"; // the public half: it can only check updates, not make them
}

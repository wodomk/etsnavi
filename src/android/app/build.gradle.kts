plugins {
    id("com.android.application")
}

android {
    namespace = "com.etsnavi.app"
    compileSdk = 37

    defaultConfig {
        applicationId = "com.etsnavi.app"
        minSdk = 19          // Android 4.4 KitKat (Lenovo Tab 2 A7-10F i podobne)
        targetSdk = 19       // uprawnienia przy instalacji, bez pytania w trakcie
        versionCode = 1
        versionName = "1.0"
    }

    // tlumaczenia urzadzenia brane wprost z repo (lang/device/*.txt) + dodatki Androida (assets/android)
    sourceSets.getByName("main").assets.srcDir("../../../lang")

    buildTypes {
        release { isMinifyEnabled = false }
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_11
        targetCompatibility = JavaVersion.VERSION_11
    }

    lint {
        disable += "ExpiredTargetSdkVersion"   // celowo API 19: aplikacja jest na stare tablety, nie do sklepu
    }
}

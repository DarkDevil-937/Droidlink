plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
    id("com.google.gms.google-services")
}

android {
    namespace = "com.nothing.link.companion"
    compileSdk = 35

    defaultConfig {
        applicationId = "com.nothing.link.companion"
        minSdk = 21 // Android 5.0 - includes Fire Stick compatible
        targetSdk = 35
        versionCode = 400
        versionName = "4.0.0"
        
        // Fire Stick / Android TV compatible architectures
        ndk {
            abiFilters += listOf("armeabi-v7a", "arm64-v8a")
        }
    }

    signingConfigs {
        create("release") {
            storeFile = file("droidlink-companion.p12")
            storePassword = System.getenv("KEYSTORE_PASSWORD") ?: "android"
            keyAlias = "droidlink"
            keyPassword = System.getenv("KEY_PASSWORD") ?: "android"
            storeType = "PKCS12"
        }
    }

    buildTypes {
        release {
            signingConfig = signingConfigs.getByName("release")
        }
        debug {
            signingConfig = signingConfigs.getByName("release")
        }
    }

    // Enable Jetpack Compose
    composeOptions {
        kotlinCompilerExtensionVersion = "1.5.0"
    }

    // Kotlin compiler options
    kotlinOptions {
        jvmTarget = "1.8"
    }
}

dependencies {
    implementation("androidx.core:core-ktx:1.12.0")
    implementation("androidx.lifecycle:lifecycle-runtime-ktx:2.7.0")
    implementation("androidx.activity:activity-ktx:1.8.2")
    implementation("com.google.android.material:material:1.11.0")
    implementation("androidx.compose.material3:material3:1.1.2")
    implementation("androidx.compose.ui:ui:1.5.4")
    implementation("androidx.compose.ui:ui-tooling-preview:1.5.4")
    implementation("androidx.lifecycle:lifecycle-livedata-ktx:2.7.0")
    implementation("androidx.lifecycle:lifecycle-viewmodel-ktx:2.7.0")
}
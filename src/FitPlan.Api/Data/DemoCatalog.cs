using FitPlan.Api.Domain;

namespace FitPlan.Api.Data;

/// <summary>
/// Banche dati iniziali della demo. I valori per 100 g sono indicativi, arrotondati da tabelle di composizione
/// pubbliche: servono a mostrare i calcoli, non a costruire diete reali.
/// </summary>
public static class DemoCatalog
{
    public static List<Food> Foods() =>
    [
        // Cereali e derivati
        F("Fiocchi d'avena", FoodCategory.Grains, 372, 13.5, 58.7, 7.0, 10.0),
        F("Pasta di semola", FoodCategory.Grains, 353, 12.5, 72.0, 1.5, 3.0),
        F("Pasta integrale", FoodCategory.Grains, 340, 13.4, 64.0, 2.5, 8.0),
        F("Riso basmati", FoodCategory.Grains, 351, 7.5, 78.0, 0.9, 1.5),
        F("Riso integrale", FoodCategory.Grains, 337, 7.5, 72.0, 2.5, 3.5),
        F("Pane integrale", FoodCategory.Grains, 230, 8.5, 42.0, 2.5, 7.0),
        F("Pane di grano duro", FoodCategory.Grains, 265, 9.0, 52.0, 1.5, 3.0),
        F("Gallette di riso", FoodCategory.Grains, 380, 8.0, 81.0, 2.8, 4.0),
        F("Fette biscottate integrali", FoodCategory.Grains, 380, 13.0, 66.0, 6.5, 9.0),
        F("Farro perlato", FoodCategory.Grains, 335, 15.0, 67.0, 2.5, 6.8),
        F("Quinoa", FoodCategory.Grains, 368, 14.1, 64.0, 6.1, 7.0),
        F("Patate", FoodCategory.Vegetables, 77, 2.0, 17.0, 0.1, 2.2),
        F("Patate dolci", FoodCategory.Vegetables, 86, 1.6, 20.0, 0.1, 3.0),
        // Proteine
        F("Petto di pollo", FoodCategory.Protein, 100, 23.3, 0.0, 0.8, 0),
        F("Fesa di tacchino", FoodCategory.Protein, 107, 24.0, 0.0, 1.2, 0),
        F("Manzo magro (girello)", FoodCategory.Protein, 110, 21.5, 0.0, 2.5, 0),
        F("Salmone fresco", FoodCategory.Protein, 185, 20.0, 0.0, 12.0, 0),
        F("Merluzzo", FoodCategory.Protein, 71, 17.0, 0.0, 0.3, 0),
        F("Tonno al naturale", FoodCategory.Protein, 103, 25.0, 0.0, 0.3, 0),
        F("Orata", FoodCategory.Protein, 121, 19.7, 0.0, 3.8, 0),
        F("Uova intere", FoodCategory.Protein, 128, 12.4, 0.0, 8.7, 0),
        F("Albume d'uovo", FoodCategory.Protein, 43, 10.7, 0.0, 0.2, 0),
        F("Bresaola", FoodCategory.Protein, 151, 32.0, 0.0, 2.6, 0),
        F("Prosciutto crudo sgrassato", FoodCategory.Protein, 145, 28.0, 0.0, 3.5, 0),
        F("Tofu", FoodCategory.Protein, 120, 13.0, 1.5, 7.0, 0.5),
        F("Proteine del siero (whey)", FoodCategory.Protein, 380, 78.0, 7.0, 5.0, 0),
        // Latticini
        F("Yogurt greco 0%", FoodCategory.Dairy, 57, 10.0, 4.0, 0.0, 0),
        F("Yogurt bianco intero", FoodCategory.Dairy, 66, 3.8, 4.3, 3.9, 0),
        F("Latte parzialmente scremato", FoodCategory.Dairy, 46, 3.5, 5.0, 1.5, 0),
        F("Bevanda di soia", FoodCategory.Dairy, 39, 3.3, 2.5, 1.8, 0.5),
        F("Ricotta vaccina", FoodCategory.Dairy, 146, 8.8, 3.5, 10.9, 0),
        F("Fiocchi di latte", FoodCategory.Dairy, 92, 12.0, 3.0, 4.0, 0),
        F("Parmigiano Reggiano", FoodCategory.Dairy, 392, 33.0, 0.0, 28.4, 0),
        F("Mozzarella", FoodCategory.Dairy, 253, 18.7, 0.7, 19.5, 0),
        // Legumi
        F("Ceci cotti", FoodCategory.Legumes, 120, 7.0, 18.0, 2.4, 6.0),
        F("Lenticchie cotte", FoodCategory.Legumes, 92, 6.9, 15.0, 0.4, 7.0),
        F("Fagioli borlotti cotti", FoodCategory.Legumes, 103, 7.0, 17.0, 0.6, 6.5),
        F("Piselli", FoodCategory.Legumes, 76, 5.5, 12.4, 0.6, 5.2),
        // Verdura
        F("Zucchine", FoodCategory.Vegetables, 13, 1.3, 1.4, 0.1, 1.2),
        F("Broccoli", FoodCategory.Vegetables, 27, 3.0, 3.1, 0.4, 3.1),
        F("Spinaci", FoodCategory.Vegetables, 23, 3.4, 2.9, 0.7, 1.9),
        F("Insalata mista", FoodCategory.Vegetables, 17, 1.5, 2.2, 0.3, 1.5),
        F("Pomodori", FoodCategory.Vegetables, 19, 1.0, 3.5, 0.2, 1.0),
        F("Carote", FoodCategory.Vegetables, 35, 1.1, 7.6, 0.2, 3.1),
        F("Peperoni", FoodCategory.Vegetables, 26, 0.9, 4.2, 0.3, 1.9),
        F("Melanzane", FoodCategory.Vegetables, 18, 1.1, 2.6, 0.1, 2.6),
        // Frutta
        F("Mela", FoodCategory.Fruit, 53, 0.3, 13.0, 0.1, 2.0),
        F("Banana", FoodCategory.Fruit, 89, 1.1, 21.0, 0.3, 2.6),
        F("Arancia", FoodCategory.Fruit, 39, 0.8, 8.5, 0.2, 1.6),
        F("Kiwi", FoodCategory.Fruit, 51, 1.1, 10.0, 0.5, 2.2),
        F("Mirtilli", FoodCategory.Fruit, 45, 0.7, 10.0, 0.3, 2.5),
        F("Fragole", FoodCategory.Fruit, 33, 0.7, 6.0, 0.4, 1.6),
        F("Pera", FoodCategory.Fruit, 41, 0.3, 9.5, 0.1, 3.1),
        // Grassi e frutta secca
        F("Olio extravergine d'oliva", FoodCategory.Fats, 899, 0.0, 0.0, 99.9, 0),
        F("Mandorle", FoodCategory.Fats, 603, 22.0, 4.6, 55.3, 12.7),
        F("Noci", FoodCategory.Fats, 689, 14.3, 5.1, 68.1, 6.2),
        F("Burro d'arachidi", FoodCategory.Fats, 623, 25.0, 12.0, 50.0, 6.0),
        F("Avocado", FoodCategory.Fats, 231, 4.4, 1.8, 23.0, 3.3),
        F("Semi di chia", FoodCategory.Fats, 486, 17.0, 7.7, 31.0, 34.0),
        // Altro
        F("Miele", FoodCategory.Other, 304, 0.6, 80.0, 0.0, 0),
        F("Cioccolato fondente 85%", FoodCategory.Other, 600, 11.0, 19.0, 50.0, 12.0),
        F("Pizza margherita", FoodCategory.Other, 255, 10.0, 32.0, 9.0, 2.0),
        F("Biscotti secchi", FoodCategory.Other, 416, 6.6, 79.0, 7.9, 2.5),
        F("Gelato alla crema", FoodCategory.Other, 218, 3.9, 25.0, 11.5, 0),
        F("Barretta proteica", FoodCategory.Other, 350, 33.0, 30.0, 10.0, 6.0),
    ];

    public static List<Exercise> Exercises() =>
    [
        E("Squat con bilanciere", MuscleGroup.Legs, "Bilanciere"),
        E("Leg press", MuscleGroup.Legs, "Macchina"),
        E("Affondi con manubri", MuscleGroup.Legs, "Manubri"),
        E("Leg extension", MuscleGroup.Legs, "Macchina"),
        E("Leg curl", MuscleGroup.Legs, "Macchina"),
        E("Stacco rumeno", MuscleGroup.Glutes, "Bilanciere"),
        E("Hip thrust", MuscleGroup.Glutes, "Bilanciere"),
        E("Abductor machine", MuscleGroup.Glutes, "Macchina"),
        E("Panca piana", MuscleGroup.Chest, "Bilanciere"),
        E("Panca inclinata con manubri", MuscleGroup.Chest, "Manubri"),
        E("Croci ai cavi", MuscleGroup.Chest, "Cavi"),
        E("Piegamenti sulle braccia", MuscleGroup.Chest, "Corpo libero"),
        E("Trazioni alla sbarra", MuscleGroup.Back, "Corpo libero"),
        E("Lat machine", MuscleGroup.Back, "Macchina"),
        E("Rematore con bilanciere", MuscleGroup.Back, "Bilanciere"),
        E("Pulley basso", MuscleGroup.Back, "Cavi"),
        E("Stacco da terra", MuscleGroup.Back, "Bilanciere"),
        E("Military press", MuscleGroup.Shoulders, "Bilanciere"),
        E("Alzate laterali", MuscleGroup.Shoulders, "Manubri"),
        E("Face pull", MuscleGroup.Shoulders, "Cavi"),
        E("Curl con manubri", MuscleGroup.Arms, "Manubri"),
        E("Push down ai cavi", MuscleGroup.Arms, "Cavi"),
        E("Dip alle parallele", MuscleGroup.Arms, "Corpo libero"),
        E("Plank", MuscleGroup.Core, "Corpo libero"),
        E("Crunch inverso", MuscleGroup.Core, "Corpo libero"),
        E("Pallof press", MuscleGroup.Core, "Cavi"),
        E("Kettlebell swing", MuscleGroup.FullBody, "Kettlebell"),
        E("Thruster con manubri", MuscleGroup.FullBody, "Manubri"),
        E("Corsa su tapis roulant", MuscleGroup.Cardio, "Tapis roulant"),
        E("Cyclette a intervalli", MuscleGroup.Cardio, "Cyclette"),
        E("Vogatore", MuscleGroup.Cardio, "Vogatore"),
    ];

    private static Food F(string name, FoodCategory c, double kcal, double p, double carbs, double fat, double fiber) =>
        new() { Name = name, Category = c, Kcal = kcal, Protein = p, Carbs = carbs, Fat = fat, Fiber = fiber };

    private static Exercise E(string name, MuscleGroup g, string equipment) => new() { Name = name, MuscleGroup = g, Equipment = equipment };
}

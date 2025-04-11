using UnityEngine;

public class Size : MonoBehaviour
{
    public Transform object1;
    public Transform object2;

    private Vector3 originalScale1;
    private Vector3 originalScale2;
    private Vector3 originalPosition1;
    private Vector3 originalPosition2;

    public Vector3 sizeOption1_Obj1 = new Vector3(2f, 2f, 4f);
    public Vector3 sizeOption1_Obj2 = new Vector3(1.5f, 1.5f, 4f);

    public Vector3 sizeOption2_Obj1 = new Vector3(2.5f, 2.5f, 5f);
    public Vector3 sizeOption2_Obj2 = new Vector3(2f, 2f, 5f);

    public Vector3 sizeOption3_Obj1 = new Vector3(3f, 3f, 7f);
    public Vector3 sizeOption3_Obj2 = new Vector3(2.5f, 2.5f, 7f);

    public Vector3 sizeOption4_Obj1 = new Vector3(3.5f, 3.5f, 9f);
    public Vector3 sizeOption4_Obj2 = new Vector3(3f, 3f, 9f);

    public Vector3 sizeOption5_Obj1 = new Vector3(4f, 4f, 12f);
    public Vector3 sizeOption5_Obj2 = new Vector3(3.5f, 3.5f, 12f);

    void Start()
    {
        if (object1 != null)
        {
            originalScale1 = object1.localScale;
            originalPosition1 = object1.position;
        }
        if (object2 != null)
        {
            originalScale2 = object2.localScale;
            originalPosition2 = object2.position;
        }
    }

    public void ChangeSize1() => SetSize(sizeOption1_Obj1, sizeOption1_Obj2);
    public void ChangeSize2() => SetSize(sizeOption2_Obj1, sizeOption2_Obj2);
    public void ChangeSize3() => SetSize(sizeOption3_Obj1, sizeOption3_Obj2);
    public void ChangeSize4() => SetSize(sizeOption4_Obj1, sizeOption4_Obj2);
    public void ChangeSize5() => SetSize(sizeOption5_Obj1, sizeOption5_Obj2);

    public void ResetSize()
    {
        SetSize(originalScale1, originalScale2);
        ResetPosition();
    }

    private void SetSize(Vector3 newSize1, Vector3 newSize2)
    {
        if (object1 != null)
        {
            object1.localScale = newSize1;
            MoveBackward(object1, newSize1);
        }
        if (object2 != null)
        {
            object2.localScale = newSize2;
            MoveBackward(object2, newSize2);
        }
        SeparateObjects(); // Verificar colisión y separar si es necesario
    }

    private void ResetPosition()
    {
        if (object1 != null) object1.position = originalPosition1;
        if (object2 != null) object2.position = originalPosition2;
    }

    private void MoveBackward(Transform obj, Vector3 newSize)
    {
        float scaleFactor = newSize.z * 0.2f; // Ajuste del factor según el tamaño en Z
        obj.position += new Vector3(0, 0, scaleFactor); // Se cambia el signo para mover hacia atrás
    }

    private void SeparateObjects()
    {
        if (object1 == null || object2 == null) return;

        Collider col1 = object1.GetComponent<Collider>();
        Collider col2 = object2.GetComponent<Collider>();

        if (col1 == null || col2 == null) return;

        if (col1.bounds.Intersects(col2.bounds)) // Si los objetos se superponen
        {
            Vector3 direction = (object1.position - object2.position).normalized;
            float distance = (col1.bounds.extents.magnitude + col2.bounds.extents.magnitude) * 1.5f; // Aumento del factor de separación

            // Mover ambos objetos en direcciones opuestas para separarlos
            object1.position += direction * distance;
            object2.position -= direction * distance;
        }
    }
}

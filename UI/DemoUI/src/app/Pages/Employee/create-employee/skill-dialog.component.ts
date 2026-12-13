import { Component, OnInit, Inject, ViewChild } from '@angular/core';
import { ErrorStateMatcher } from '@angular/material/core';
import { MatLegacyDialogClose as MatDialogClose, MatLegacyDialogRef as MatDialogRef, MAT_LEGACY_DIALOG_DATA as MAT_DIALOG_DATA } from '@angular/material/legacy-dialog';
import { MatLegacyPaginator as MatPaginator } from '@angular/material/legacy-paginator';
import { UntypedFormGroup, UntypedFormBuilder,FormControl, Validators, AbstractControl, FormGroupDirective, NgForm } from '@angular/forms';
import { SkillSet } from '../../../model/Employee';
import { ValidatorErrorMessage } from '../../../Shared/Validators/ValidatorErrorMessage';
import { CustomValidators, CrossFieldErrorMatcher } from '../../../Shared/Validators/CustomValidator';


@Component({
  selector: 'app-skill-dialog',
  templateUrl: './skill-dialog.component.html',
  styleUrls: []
})
export class SkillDialogComponent {

  skillForm: UntypedFormGroup;
  Technology: string;
  StartDate: Date;
  EndDate: Date;
  errorMatcher = new CrossFieldErrorMatcher();
  
  
  constructor(fb: UntypedFormBuilder, public dialogRef: MatDialogRef<SkillDialogComponent>,
    @Inject(MAT_DIALOG_DATA) public data: SkillSet) {
    this.Technology = data.Technology;
    this.StartDate = data.StartDate;
    this.EndDate = data.EndDate;
    this.skillForm = fb.group({
      Technology: ['', Validators.required],
      dateGroup: fb.group({ StartDate: ['', Validators.required], EndDate: ''},
                            {validators: CustomValidators.dateCompare()}) 
    });
  }

  onNoClick(): void {
      this.dialogRef.close();
  }
  saveSkill() {
    const { value, valid } = this.skillForm;
    if (valid) {
      this.dialogRef.close({ Technology: value.Technology, skillfromDate: value.dateGroup.StartDate,
        skilltoDate: value.dateGroup.EndDate});
    }
  }
  getErrorMessage(control: AbstractControl, field: string)
  {
     return ValidatorErrorMessage.getErrorMessage(control, field);
  }
}
